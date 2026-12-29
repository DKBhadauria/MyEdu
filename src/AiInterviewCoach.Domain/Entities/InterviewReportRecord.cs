using AiInterviewCoach.Domain.Common;

namespace AiInterviewCoach.Domain.Entities;

/// <summary>Persisted interview report (one per completed interview). The report body is stored as JSON.</summary>
public sealed class InterviewReportRecord : Entity
{
    public Guid CandidateId { get; private set; }
    public Guid InterviewSessionId { get; private set; }
    public double OverallScore { get; private set; }
    public double ReadinessScore { get; private set; }
    public string ReportJson { get; private set; } = "{}";
    public DateTime GeneratedAt { get; private set; } = DateTime.UtcNow;

    private InterviewReportRecord() { } // EF Core

    public InterviewReportRecord(Guid candidateId, Guid interviewSessionId, double overallScore, double readinessScore, string reportJson)
    {
        if (candidateId == Guid.Empty) throw new ArgumentException("CandidateId cannot be empty.", nameof(candidateId));
        if (interviewSessionId == Guid.Empty) throw new ArgumentException("InterviewSessionId cannot be empty.", nameof(interviewSessionId));
        if (string.IsNullOrWhiteSpace(reportJson)) throw new ArgumentException("Report cannot be empty.", nameof(reportJson));
        Id = Guid.NewGuid();
        CandidateId = candidateId;
        InterviewSessionId = interviewSessionId;
        OverallScore = overallScore;
        ReadinessScore = readinessScore;
        ReportJson = reportJson;
    }
}
