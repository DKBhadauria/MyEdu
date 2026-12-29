using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using AiInterviewCoach.Application.Common.Interfaces;
using Microsoft.Extensions.Caching.Memory;

namespace AiInterviewCoach.Infrastructure.Rag;

/// <summary>
/// Deterministic, offline embedding based on hashed uni/bi-grams with light stemming (sign-hashing trick).
/// Captures lexical similarity, not deep semantics: intended for development, tests and as a no-dependency fallback.
/// Use Ollama or a cloud embedding model for real semantic search.
/// </summary>
public sealed partial class LocalHashEmbeddingService : IEmbeddingService
{
    public const int Dimensions = 384;
    private static readonly HashSet<string> Stop = new(StringComparer.Ordinal)
    {
        "a","an","the","and","or","of","to","in","on","for","with","is","are","was","were","be","by","as","at","it","its","this","that",
        "from","how","what","why","when","do","does","did","can","you","your","i","we","they","their","not","no","if","so","than","then","use","used","using"
    };

    public string Name => "local-hash-384";

    public Task<IReadOnlyList<float[]>> EmbedAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<float[]>>(texts.Select(Embed).ToList());

    public static float[] Embed(string text)
    {
        var tokens = Tokenize(text);
        var v = new float[Dimensions];
        void Add(string feature, float weight)
        {
            var h = Fnv1a(feature);
            var idx = (int)(h % Dimensions);
            var sign = ((h >> 16) & 1) == 0 ? 1f : -1f;
            v[idx] += sign * weight;
        }
        for (var i = 0; i < tokens.Count; i++)
        {
            Add(tokens[i], 1f);
            if (i + 1 < tokens.Count) Add(tokens[i] + " " + tokens[i + 1], 0.6f);
        }

        var norm = MathF.Sqrt(v.Sum(x => x * x));
        if (norm > 0) for (var i = 0; i < v.Length; i++) v[i] /= norm;
        return v;
    }

    private static List<string> Tokenize(string text)
    {
        var list = new List<string>();
        foreach (Match m in WordRegex().Matches(text.ToLowerInvariant()))
        {
            var w = m.Value.Trim('.', '-');
            if (w.Length < 2 || Stop.Contains(w)) continue;
            list.Add(Stem(w));
        }
        return list;
    }

    private static string Stem(string w)
    {
        foreach (var suffix in new[] { "ations", "ation", "ings", "ing", "ies", "ied", "ed", "es", "s" })
            if (w.Length > suffix.Length + 3 && w.EndsWith(suffix, StringComparison.Ordinal))
                return suffix is "ies" or "ied" ? w[..^suffix.Length] + "y" : w[..^suffix.Length];
        return w;
    }

    private static uint Fnv1a(string s)
    {
        var h = 2166136261u;
        foreach (var b in Encoding.UTF8.GetBytes(s)) { h ^= b; h *= 16777619u; }
        return h;
    }

    [GeneratedRegex(@"[a-z0-9#+.]+")]
    private static partial Regex WordRegex();
}

/// <summary>Embeddings from a local Ollama server (POST /api/embed). No API key leaves the machine.</summary>
public sealed class OllamaEmbeddingService : IEmbeddingService
{
    private readonly HttpClient _http;
    private readonly string _model;

    public OllamaEmbeddingService(HttpClient http, string model)
    {
        _http = http;
        _model = model;
    }

    public string Name => $"ollama:{_model}";

    public async Task<IReadOnlyList<float[]>> EmbedAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken = default)
    {
        using var response = await _http.PostAsJsonAsync("api/embed", new { model = _model, input = texts }, cancellationToken);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<OllamaResponse>(cancellationToken)
                   ?? throw new InvalidOperationException("Empty response from Ollama.");
        if (body.Embeddings is null || body.Embeddings.Count != texts.Count)
            throw new InvalidOperationException("Ollama returned an unexpected number of embeddings.");
        return body.Embeddings.Select(Normalize).ToList();
    }

    private static float[] Normalize(float[] v)
    {
        var n = MathF.Sqrt(v.Sum(x => x * x));
        return n > 0 ? v.Select(x => x / n).ToArray() : v;
    }

    private sealed record OllamaResponse([property: JsonPropertyName("embeddings")] List<float[]>? Embeddings);
}

/// <summary>Caches embeddings by content hash so identical text (queries, re-indexing) is never embedded twice.</summary>
public sealed class CachingEmbeddingService : IEmbeddingService
{
    private readonly IEmbeddingService _inner;
    private readonly IMemoryCache _cache;

    public CachingEmbeddingService(IEmbeddingService inner, IMemoryCache cache)
    {
        _inner = inner;
        _cache = cache;
    }

    public string Name => _inner.Name;

    public async Task<IReadOnlyList<float[]>> EmbedAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken = default)
    {
        var keys = texts.Select(t => $"emb:{_inner.Name}:{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(t)))}").ToList();
        var result = new float[texts.Count][];
        var missing = new List<int>();
        for (var i = 0; i < texts.Count; i++)
        {
            if (_cache.TryGetValue(keys[i], out float[]? hit) && hit is not null) result[i] = hit;
            else missing.Add(i);
        }

        if (missing.Count > 0)
        {
            var fresh = await _inner.EmbedAsync(missing.Select(i => texts[i]).ToList(), cancellationToken);
            for (var k = 0; k < missing.Count; k++)
            {
                result[missing[k]] = fresh[k];
                _cache.Set(keys[missing[k]], fresh[k], new MemoryCacheEntryOptions { Size = 1, SlidingExpiration = TimeSpan.FromHours(1) });
            }
        }
        return result;
    }
}
