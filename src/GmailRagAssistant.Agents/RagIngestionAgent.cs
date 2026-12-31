using System.Text.Json;
using GmailRagAssistant.Agents.Rag;

namespace GmailRagAssistant.Agents;

public interface IRagIngestionAgent
{
    /// <summary>Uploads a file (or Playwright-fetched URL text, as a synthetic .txt file) for RAG indexing via the MCP server. No prompt/LLM call - deterministic pipeline.</summary>
    Task<DocumentSummaryDto> IngestAsync(string fileName, byte[] content, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DocumentSummaryDto>> ListDocumentsAsync(CancellationToken cancellationToken = default);

    Task DeleteDocumentAsync(string documentId, CancellationToken cancellationToken = default);
}

public sealed class RagIngestionAgent : IRagIngestionAgent
{
    private readonly IMcpRagClient _mcpClient;

    public RagIngestionAgent(IMcpRagClient mcpClient)
    {
        _mcpClient = mcpClient;
    }

    public async Task<DocumentSummaryDto> IngestAsync(string fileName, byte[] content, CancellationToken cancellationToken = default)
    {
        var json = await _mcpClient.CallToolAsync(
            "upload_document",
            new Dictionary<string, object?>
            {
                ["fileName"] = fileName,
                ["contentBase64"] = Convert.ToBase64String(content)
            },
            cancellationToken);

        return JsonSerializer.Deserialize<DocumentSummaryDto>(json)
            ?? throw new InvalidOperationException("upload_document returned an unparseable response.");
    }

    public async Task<IReadOnlyList<DocumentSummaryDto>> ListDocumentsAsync(CancellationToken cancellationToken = default)
    {
        var json = await _mcpClient.CallToolAsync("list_documents", new Dictionary<string, object?>(), cancellationToken);
        return JsonSerializer.Deserialize<List<DocumentSummaryDto>>(json) ?? [];
    }

    public Task DeleteDocumentAsync(string documentId, CancellationToken cancellationToken = default)
        => _mcpClient.CallToolAsync("delete_document", new Dictionary<string, object?> { ["documentId"] = documentId }, cancellationToken);
}
