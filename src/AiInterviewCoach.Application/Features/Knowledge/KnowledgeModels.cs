namespace AiInterviewCoach.Application.Features.Knowledge;

public sealed class RagOptions
{
    public const string SectionName = "Rag";

    /// <summary>Minimum cosine similarity for a chunk to be used. Depends on the embedding model.</summary>
    public double MinScore { get; set; } = 0.12;
    public int DefaultTopK { get; set; } = 4;
    public const int MaxTopK = 10;
    public const int MaxQueryLength = 500;
    public long MaxFileBytes { get; set; } = 5 * 1024 * 1024;
    public int MaxDocumentsPerCandidate { get; set; } = 20;
    public int MaxChunksPerDocument { get; set; } = 400;
    public int EmbeddingBatchSize { get; set; } = 32;
}

public sealed record KnowledgeDocumentDto(
    Guid Id,
    string Title,
    string FileName,
    string? Technology,
    string? SourceUrl,
    bool IsSystem,
    int ChunkCount,
    DateTime IndexedAt);

public sealed record IngestResultDto(KnowledgeDocumentDto Document, bool AlreadyIndexed, int SkippedChunks);

/// <summary>A source that supports (part of) an answer or search result.</summary>
public sealed record Citation(
    int Index,
    Guid DocumentId,
    string DocumentName,
    int? PageNumber,
    string? Section,
    Guid ChunkId,
    string? SourceUrl,
    string Snippet,
    double Score);

public sealed record SearchResultDto(string Query, IReadOnlyList<Citation> Results);

/// <summary>Grounded answer. Mode: "AI" (LLM, cited), "Extractive" (LLM unavailable/ungrounded: quoted sources), "NoResults".</summary>
public sealed record RagAnswerDto(string Question, string Answer, bool Grounded, string Mode, IReadOnlyList<Citation> Citations);

public sealed class KnowledgeValidationException(string message) : Exception(message);
