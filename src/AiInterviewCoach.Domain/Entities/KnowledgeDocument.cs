using AiInterviewCoach.Domain.Common;

namespace AiInterviewCoach.Domain.Entities;

/// <summary>
/// A document in the knowledge base. OwnerCandidateId == null means a built-in "system" document visible to everyone;
/// otherwise the document is private to that candidate.
/// </summary>
public sealed class KnowledgeDocument : Entity
{
    private readonly List<KnowledgeChunk> _chunks = [];

    public Guid? OwnerCandidateId { get; private set; }
    public string FileName { get; private set; } = string.Empty;
    public string Title { get; private set; } = string.Empty;
    public string? Technology { get; private set; }
    public string? SourceUrl { get; private set; }
    public string ContentHash { get; private set; } = string.Empty;
    public int ChunkCount { get; private set; }
    public DateTime IndexedAt { get; private set; } = DateTime.UtcNow;

    public IReadOnlyCollection<KnowledgeChunk> Chunks => _chunks.AsReadOnly();

    private KnowledgeDocument() { } // EF Core

    public KnowledgeDocument(Guid? ownerCandidateId, string fileName, string title, string? technology, string? sourceUrl, string contentHash)
    {
        if (string.IsNullOrWhiteSpace(fileName)) throw new ArgumentException("File name cannot be empty.", nameof(fileName));
        if (string.IsNullOrWhiteSpace(contentHash)) throw new ArgumentException("Content hash cannot be empty.", nameof(contentHash));
        Id = Guid.NewGuid();
        OwnerCandidateId = ownerCandidateId;
        FileName = fileName.Trim();
        Title = string.IsNullOrWhiteSpace(title) ? FileName : title.Trim();
        Technology = string.IsNullOrWhiteSpace(technology) ? null : technology.Trim();
        SourceUrl = string.IsNullOrWhiteSpace(sourceUrl) ? null : sourceUrl.Trim();
        ContentHash = contentHash;
    }

    public bool IsSystem => OwnerCandidateId is null;

    public KnowledgeChunk AddChunk(int index, string text, int? pageNumber, string? section, string? technology)
    {
        var chunk = new KnowledgeChunk(Id, index, text, pageNumber, section, technology ?? Technology);
        _chunks.Add(chunk);
        ChunkCount = _chunks.Count;
        return chunk;
    }
}

public sealed class KnowledgeChunk : Entity
{
    public Guid KnowledgeDocumentId { get; private set; }
    public int ChunkIndex { get; private set; }
    public string Text { get; private set; } = string.Empty;
    public int? PageNumber { get; private set; }
    public string? Section { get; private set; }
    public string? Technology { get; private set; }

    private KnowledgeChunk() { } // EF Core

    internal KnowledgeChunk(Guid documentId, int index, string text, int? pageNumber, string? section, string? technology)
    {
        Id = Guid.NewGuid();
        KnowledgeDocumentId = documentId;
        ChunkIndex = index;
        Text = text;
        PageNumber = pageNumber;
        Section = section;
        Technology = technology;
    }
}
