using System.ComponentModel;
using System.Text.Json;
using ModelContextProtocol.Server;
using GmailRagAssistant.McpServer.Azure;

namespace GmailRagAssistant.McpServer.Tools;

/// <summary>
/// MCP tools exposing Azure Blob Storage + Azure AI Search to MCP clients (RagIngestionAgent,
/// RagQaAgent). This is the only place in the codebase that talks to Blob Storage/AI Search directly.
/// </summary>
[McpServerToolType]
public sealed class AzureRagTools
{
    private readonly IAzureRagService _ragService;

    public AzureRagTools(IAzureRagService ragService)
    {
        _ragService = ragService;
    }

    [McpServerTool(Name = "upload_document"), Description("Stores a file in Blob Storage and, if it's a PDF/Excel/Word document, indexes it for RAG search. Images are stored but not indexed.")]
    public async Task<string> UploadDocumentAsync(
        [Description("The original file name, including extension (e.g. report.pdf).")] string fileName,
        [Description("The file's raw bytes, base64-encoded.")] string contentBase64)
    {
        var bytes = Convert.FromBase64String(contentBase64);
        using var stream = new MemoryStream(bytes);
        var summary = await _ragService.UploadDocumentAsync(fileName, stream);
        return JsonSerializer.Serialize(summary);
    }

    [McpServerTool(Name = "list_documents"), Description("Lists all documents currently stored (uploaded files and ingested URLs).")]
    public async Task<string> ListDocumentsAsync()
    {
        var documents = await _ragService.ListDocumentsAsync();
        return JsonSerializer.Serialize(documents);
    }

    [McpServerTool(Name = "delete_document"), Description("Deletes a document (and its search index chunks) by document id.")]
    public async Task DeleteDocumentAsync(
        [Description("The document id returned by upload_document or list_documents.")] string documentId)
    {
        await _ragService.DeleteDocumentAsync(documentId);
    }

    [McpServerTool(Name = "search_documents"), Description("Searches indexed document chunks for content relevant to a query, returning matching chunks with their source file and relevance score.")]
    public async Task<string> SearchDocumentsAsync(
        [Description("The search query, typically the user's question.")] string query,
        [Description("Maximum number of matching chunks to return.")] int topK)
    {
        var results = await _ragService.SearchDocumentsAsync(query, topK);
        return JsonSerializer.Serialize(results);
    }
}
