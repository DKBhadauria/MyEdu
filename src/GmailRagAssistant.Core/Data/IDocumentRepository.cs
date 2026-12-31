namespace GmailRagAssistant.Core.Data;

public interface IDocumentRepository
{
    Task AddDocumentAsync(DocumentRecord document, CancellationToken cancellationToken = default);

    Task AddChunksAsync(IReadOnlyList<DocumentChunkRecord> chunks, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DocumentRecord>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<string>> GetChunkVectorIdsAsync(string documentId, CancellationToken cancellationToken = default);

    Task DeleteDocumentAsync(string documentId, CancellationToken cancellationToken = default);
}
