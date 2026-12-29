using AiInterviewCoach.Domain.Common;

namespace AiInterviewCoach.Domain.Entities;

/// <summary>
/// Candidate memory model for the rolling-window SQLite memory store.
/// Contains recent evaluations, topic strengths/weaknesses, and adaptive state.
/// </summary>
public sealed class CandidateMemory : Entity
{
    public Guid CandidateId { get; private set; }
    public string Email { get; private set; } = string.Empty;
    public string SummaryNotes { get; private set; } = string.Empty;
    public DateTime LastEvaluatedAt { get; private set; }

    private CandidateMemory() { } // EF Core

    public CandidateMemory(Guid candidateId, string email, string? summaryNotes = null)
    {
        if (candidateId == Guid.Empty)
            throw new ArgumentException("CandidateId cannot be empty.", nameof(candidateId));
        if (string.IsNullOrWhiteSpace(email))
            throw new ArgumentException("Email cannot be empty.", nameof(email));

        CandidateId = candidateId;
        Email = email.Trim().ToLowerInvariant();
        SummaryNotes = summaryNotes ?? string.Empty;
        LastEvaluatedAt = DateTime.UtcNow;
    }

    public void UpdateMemory(string summaryNotes)
    {
        SummaryNotes = summaryNotes;
        LastEvaluatedAt = DateTime.UtcNow;
        MarkUpdated();
    }
}
