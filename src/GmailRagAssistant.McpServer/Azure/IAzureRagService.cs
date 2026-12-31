namespace GmailRagAssistant.McpServer.Azure;

public sealed record DocumentSummary(string DocumentId, string SourceName, string SourceType, DateTimeOffset UploadedAt);

public sealed record SearchResultChunk(string SourceName, string DocumentId, string Content, double Score);

public interface IAzureRagService
{
    /// <summary>Stores the raw file in Blob Storage; if it's a supported document type (pdf/xlsx/docx), also extracts, chunks, embeds, and indexes it for search.</summary>
    Task<DocumentSummary> UploadDocumentAsync(string fileName, Stream content, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DocumentSummary>> ListDocumentsAsync(CancellationToken cancellationToken = default);

    Task DeleteDocumentAsync(string documentId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SearchResultChunk>> SearchDocumentsAsync(string query, int topK, CancellationToken cancellationToken = default);
}
