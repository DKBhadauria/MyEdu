using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using AiInterviewCoach.Application.Common.Interfaces;

namespace AiInterviewCoach.Infrastructure.Rag;

/// <summary>Process-local vector store (brute-force cosine). For development, tests and single-instance demos only.</summary>
public sealed class InMemoryVectorStore : IVectorStore
{
    private readonly ConcurrentDictionary<Guid, VectorPoint> _points = new();

    public string Name => "in-memory";
    public bool IsPersistent => false;

    public Task UpsertAsync(IReadOnlyList<VectorPoint> points, CancellationToken cancellationToken = default)
    {
        foreach (var p in points) _points[p.Id] = p;
        return Task.CompletedTask;
    }

    public Task DeleteByDocumentAsync(Guid documentId, CancellationToken cancellationToken = default)
    {
        foreach (var kv in _points.Where(kv => kv.Value.Payload.DocumentId == documentId).ToList()) _points.TryRemove(kv.Key, out _);
        return Task.CompletedTask;
    }

    public Task<bool> HasDocumentAsync(Guid documentId, CancellationToken cancellationToken = default)
        => Task.FromResult(_points.Values.Any(p => p.Payload.DocumentId == documentId));

    public Task<IReadOnlyList<VectorSearchHit>> SearchAsync(float[] vector, int topK, VectorSearchFilter filter, CancellationToken cancellationToken = default)
    {
        var owners = filter.OwnerIds.ToHashSet(StringComparer.Ordinal);
        var hits = _points.Values
            .Where(p => owners.Contains(p.Payload.OwnerId)
                        && (filter.Technology is null || string.Equals(p.Payload.Technology, filter.Technology, StringComparison.OrdinalIgnoreCase)))
            .Select(p => new VectorSearchHit(p.Id, Cosine(vector, p.Vector), p.Payload))
            .OrderByDescending(h => h.Score).ThenBy(h => h.ChunkId).Take(topK).ToList();
        return Task.FromResult<IReadOnlyList<VectorSearchHit>>(hits);
    }

    private static double Cosine(float[] a, float[] b)
    {
        if (a.Length != b.Length) return 0;
        double dot = 0, na = 0, nb = 0;
        for (var i = 0; i < a.Length; i++) { dot += a[i] * b[i]; na += a[i] * a[i]; nb += b[i] * b[i]; }
        return na == 0 || nb == 0 ? 0 : dot / (Math.Sqrt(na) * Math.Sqrt(nb));
    }
}

public sealed class QdrantOptions
{
    public string Url { get; set; } = "http://localhost:6333";
    public string? ApiKey { get; set; }
    public string Collection { get; set; } = "interview_coach_knowledge";
}

/// <summary>Qdrant implementation over its REST API (no SDK dependency). The collection is created on first write.</summary>
public sealed class QdrantVectorStore : IVectorStore
{
    private readonly HttpClient _http;
    private readonly string _collection;
    private readonly SemaphoreSlim _ensureLock = new(1, 1);
    private volatile int _vectorSize;

    public QdrantVectorStore(HttpClient http, QdrantOptions options)
    {
        _http = http;
        _collection = options.Collection;
    }

    public string Name => "qdrant";
    public bool IsPersistent => true;

    public async Task UpsertAsync(IReadOnlyList<VectorPoint> points, CancellationToken cancellationToken = default)
    {
        if (points.Count == 0) return;
        await EnsureCollectionAsync(points[0].Vector.Length, cancellationToken);

        var body = new JsonObject
        {
            ["points"] = new JsonArray(points.Select(p => (JsonNode)new JsonObject
            {
                ["id"] = p.Id.ToString("D"),
                ["vector"] = new JsonArray(p.Vector.Select(f => (JsonNode)JsonValue.Create(f)!).ToArray()),
                ["payload"] = new JsonObject
                {
                    ["documentId"] = p.Payload.DocumentId.ToString("D"),
                    ["documentName"] = p.Payload.DocumentName,
                    ["pageNumber"] = p.Payload.PageNumber,
                    ["section"] = p.Payload.Section,
                    ["technology"] = p.Payload.Technology,
                    ["chunkId"] = p.Payload.ChunkId.ToString("D"),
                    ["sourceUrl"] = p.Payload.SourceUrl,
                    ["ownerId"] = p.Payload.OwnerId
                }
            }).ToArray())
        };
        using var resp = await _http.PutAsync($"collections/{_collection}/points?wait=true", Json(body), cancellationToken);
        await EnsureSuccessAsync(resp, "upsert", cancellationToken);
    }

    public async Task DeleteByDocumentAsync(Guid documentId, CancellationToken cancellationToken = default)
    {
        var body = new JsonObject { ["filter"] = new JsonObject { ["must"] = new JsonArray(Match("documentId", documentId.ToString("D"))) } };
        using var resp = await _http.PostAsync($"collections/{_collection}/points/delete?wait=true", Json(body), cancellationToken);
        if (resp.StatusCode == HttpStatusCode.NotFound) return; // collection does not exist yet
        await EnsureSuccessAsync(resp, "delete", cancellationToken);
    }

    public async Task<bool> HasDocumentAsync(Guid documentId, CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["filter"] = new JsonObject { ["must"] = new JsonArray(Match("documentId", documentId.ToString("D"))) },
            ["exact"] = true
        };
        using var resp = await _http.PostAsync($"collections/{_collection}/points/count", Json(body), cancellationToken);
        if (resp.StatusCode == HttpStatusCode.NotFound) return false;
        await EnsureSuccessAsync(resp, "count", cancellationToken);
        var node = JsonNode.Parse(await resp.Content.ReadAsStringAsync(cancellationToken));
        return (node?["result"]?["count"]?.GetValue<int>() ?? 0) > 0;
    }

    public async Task<IReadOnlyList<VectorSearchHit>> SearchAsync(float[] vector, int topK, VectorSearchFilter filter, CancellationToken cancellationToken = default)
    {
        var must = new JsonArray
        {
            new JsonObject { ["key"] = "ownerId", ["match"] = new JsonObject { ["any"] = new JsonArray(filter.OwnerIds.Select(o => (JsonNode)JsonValue.Create(o)!).ToArray()) } }
        };
        if (filter.Technology is not null) must.Add(Match("technology", filter.Technology));

        var body = new JsonObject
        {
            ["vector"] = new JsonArray(vector.Select(f => (JsonNode)JsonValue.Create(f)!).ToArray()),
            ["limit"] = topK,
            ["with_payload"] = true,
            ["filter"] = new JsonObject { ["must"] = must }
        };
        using var resp = await _http.PostAsync($"collections/{_collection}/points/search", Json(body), cancellationToken);
        if (resp.StatusCode == HttpStatusCode.NotFound) return [];  // nothing indexed yet
        await EnsureSuccessAsync(resp, "search", cancellationToken);

        var node = JsonNode.Parse(await resp.Content.ReadAsStringAsync(cancellationToken));
        var hits = new List<VectorSearchHit>();
        foreach (var item in node?["result"]?.AsArray() ?? [])
        {
            var p = item?["payload"];
            if (item is null || p is null) continue;
            hits.Add(new VectorSearchHit(
                Guid.Parse(item["id"]!.GetValue<string>()), item["score"]!.GetValue<double>(),
                new VectorPayload(Guid.Parse(p["documentId"]!.GetValue<string>()), p["documentName"]?.GetValue<string>() ?? string.Empty,
                    p["pageNumber"]?.GetValue<int>(), p["section"]?.GetValue<string>(), p["technology"]?.GetValue<string>(),
                    Guid.Parse(p["chunkId"]!.GetValue<string>()), p["sourceUrl"]?.GetValue<string>(), p["ownerId"]?.GetValue<string>() ?? string.Empty)));
        }
        return hits;
    }

    private async Task EnsureCollectionAsync(int size, CancellationToken ct)
    {
        if (_vectorSize == size) return;
        await _ensureLock.WaitAsync(ct);
        try
        {
            if (_vectorSize == size) return;
            using var get = await _http.GetAsync($"collections/{_collection}", ct);
            if (get.IsSuccessStatusCode)
            {
                var existing = JsonNode.Parse(await get.Content.ReadAsStringAsync(ct))?["result"]?["config"]?["params"]?["vectors"]?["size"]?.GetValue<int>();
                if (existing is not null && existing != size)
                    throw new InvalidOperationException($"Qdrant collection '{_collection}' has vector size {existing}, but the embedding model produces {size}. Use a new collection name.");
            }
            else if (get.StatusCode == HttpStatusCode.NotFound)
            {
                var create = new JsonObject { ["vectors"] = new JsonObject { ["size"] = size, ["distance"] = "Cosine" } };
                using var put = await _http.PutAsync($"collections/{_collection}", Json(create), ct);
                await EnsureSuccessAsync(put, "create collection", ct);
                // payload indexes make filtered search fast
                foreach (var field in new[] { "ownerId", "documentId", "technology" })
                {
                    using var idx = await _http.PutAsync($"collections/{_collection}/index?wait=true",
                        Json(new JsonObject { ["field_name"] = field, ["field_schema"] = "keyword" }), ct);
                }
            }
            else await EnsureSuccessAsync(get, "get collection", ct);

            _vectorSize = size;
        }
        finally { _ensureLock.Release(); }
    }

    private static JsonObject Match(string key, string value) =>
        new() { ["key"] = key, ["match"] = new JsonObject { ["value"] = value } };

    private static StringContent Json(JsonNode node) => new(node.ToJsonString(), System.Text.Encoding.UTF8, "application/json");

    private static async Task EnsureSuccessAsync(HttpResponseMessage resp, string op, CancellationToken ct)
    {
        if (resp.IsSuccessStatusCode) return;
        var detail = await resp.Content.ReadAsStringAsync(ct);
        throw new HttpRequestException($"Qdrant {op} failed with {(int)resp.StatusCode}: {(detail.Length > 300 ? detail[..300] : detail)}");
    }
}
