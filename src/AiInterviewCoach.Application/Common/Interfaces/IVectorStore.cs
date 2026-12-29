namespace AiInterviewCoach.Application.Common.Interfaces;

/// <summary>Metadata stored with every vector (also used for citations and access filtering).</summary>
public sealed record VectorPayload(
    Guid DocumentId,
    string DocumentName,
    int? PageNumber,
    string? Section,
    string? Technology,
    Guid ChunkId,
    string? SourceUrl,
    string OwnerId); // "system" or the candidate's id

public sealed record VectorPoint(Guid Id, float[] Vector, VectorPayload Payload);

/// <summary>Only vectors whose OwnerId is in <see cref="OwnerIds"/> (and optionally matching Technology) are searched.</summary>
public sealed record VectorSearchFilter(IReadOnlyList<string> OwnerIds, string? Technology = null);

public sealed record VectorSearchHit(Guid ChunkId, double Score, VectorPayload Payload);

/// <summary>Vector database abstraction (Qdrant, in-memory, Azure AI Search ...). Business logic never depends on a concrete store.</summary>
public interface IVectorStore
{
    string Name { get; }

    /// <summary>False for stores that lose data on restart; the app re-indexes from the primary database at startup.</summary>
    bool IsPersistent { get; }

    Task UpsertAsync(IReadOnlyList<VectorPoint> points, CancellationToken cancellationToken = default);
    Task DeleteByDocumentAsync(Guid documentId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<VectorSearchHit>> SearchAsync(float[] vector, int topK, VectorSearchFilter filter, CancellationToken cancellationToken = default);
    Task<bool> HasDocumentAsync(Guid documentId, CancellationToken cancellationToken = default);
}
