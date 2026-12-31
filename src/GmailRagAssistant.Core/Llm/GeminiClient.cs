using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using GmailRagAssistant.Core.Configuration;

namespace GmailRagAssistant.Core.Llm;

public sealed class GeminiClient : ILlmClient, IEmbeddingClient
{
    private readonly HttpClient _httpClient;
    private readonly GeminiOptions _options;

    public string ProviderName => "Gemini";

    public GeminiClient(HttpClient httpClient, IOptions<GeminiOptions> options)
    {
        _httpClient = httpClient;
        _options = options.Value;
    }

    public async Task<string> CompleteAsync(string promptText, CancellationToken cancellationToken = default)
    {
        var url = $"{_options.BaseUrl}/models/{_options.Model}:generateContent?key={_options.ApiKey}";
        var request = new GeminiGenerateRequest
        {
            Contents = [new GeminiContent { Parts = [new GeminiPart { Text = promptText }] }]
        };

        using var response = await _httpClient.PostAsJsonAsync(url, request, cancellationToken);
        response.EnsureSuccessStatusCode();

        var payload = await response.Content.ReadFromJsonAsync<GeminiGenerateResponse>(cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Gemini returned an empty response.");

        return payload.Candidates.FirstOrDefault()?.Content.Parts.FirstOrDefault()?.Text
            ?? throw new InvalidOperationException("Gemini response contained no candidates.");
    }

    public async Task<float[]> EmbedAsync(string text, CancellationToken cancellationToken = default)
    {
        var url = $"{_options.BaseUrl}/models/{_options.EmbeddingModel}:embedContent?key={_options.ApiKey}";
        var request = new GeminiEmbedRequest
        {
            Content = new GeminiContent { Parts = [new GeminiPart { Text = text }] },
            OutputDimensionality = _options.EmbeddingDimensions
        };

        using var response = await _httpClient.PostAsJsonAsync(url, request, cancellationToken);
        response.EnsureSuccessStatusCode();

        var payload = await response.Content.ReadFromJsonAsync<GeminiEmbedResponse>(cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Gemini returned an empty embedding response.");

        return payload.Embedding.Values;
    }
}

internal sealed class GeminiGenerateRequest
{
    [JsonPropertyName("contents")]
    public List<GeminiContent> Contents { get; set; } = [];
}

internal sealed class GeminiContent
{
    [JsonPropertyName("parts")]
    public List<GeminiPart> Parts { get; set; } = [];
}

internal sealed class GeminiPart
{
    [JsonPropertyName("text")]
    public string Text { get; set; } = string.Empty;
}

internal sealed class GeminiGenerateResponse
{
    [JsonPropertyName("candidates")]
    public List<GeminiCandidate> Candidates { get; set; } = [];
}

internal sealed class GeminiCandidate
{
    [JsonPropertyName("content")]
    public GeminiContent Content { get; set; } = new();
}

internal sealed class GeminiEmbedRequest
{
    [JsonPropertyName("content")]
    public GeminiContent Content { get; set; } = new();

    [JsonPropertyName("outputDimensionality")]
    public int OutputDimensionality { get; set; }
}

internal sealed class GeminiEmbedResponse
{
    [JsonPropertyName("embedding")]
    public GeminiEmbedding Embedding { get; set; } = new();
}

internal sealed class GeminiEmbedding
{
    [JsonPropertyName("values")]
    public float[] Values { get; set; } = [];
}
