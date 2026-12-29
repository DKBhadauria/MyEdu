using AiInterviewCoach.Domain.Common;

namespace AiInterviewCoach.Domain.Entities;

/// <summary>
/// Represents an uploaded resume file associated with a candidate.
/// </summary>
public sealed class Resume : Entity
{
    public Guid CandidateId { get; private set; }
    public string FileName { get; private set; } = string.Empty;
    public string StoredFileName { get; private set; } = string.Empty;
    public string ContentType { get; private set; } = string.Empty;
    public long FileSizeBytes { get; private set; }
    public string? RawText { get; private set; }
    public DateTime UploadedAt { get; private set; } = DateTime.UtcNow;
    public DateTime? AnalyzedAt { get; private set; }

    private Resume() { } // EF Core

    public Resume(
        Guid candidateId,
        string fileName,
        string storedFileName,
        string contentType,
        long fileSizeBytes)
    {
        if (candidateId == Guid.Empty)
            throw new ArgumentException("CandidateId cannot be empty.", nameof(candidateId));

        if (string.IsNullOrWhiteSpace(fileName))
            throw new ArgumentException("FileName cannot be empty.", nameof(fileName));

        if (string.IsNullOrWhiteSpace(storedFileName))
            throw new ArgumentException("StoredFileName cannot be empty.", nameof(storedFileName));

        CandidateId = candidateId;
        FileName = fileName.Trim();
        StoredFileName = storedFileName.Trim();
        ContentType = contentType?.Trim() ?? "application/octet-stream";
        FileSizeBytes = fileSizeBytes;
        UploadedAt = DateTime.UtcNow;
    }

    public void RecordAnalysis(string rawText)
    {
        RawText = rawText;
        AnalyzedAt = DateTime.UtcNow;
        MarkUpdated();
    }
}
