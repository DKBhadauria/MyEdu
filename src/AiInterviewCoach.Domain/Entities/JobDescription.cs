using AiInterviewCoach.Domain.Common;

namespace AiInterviewCoach.Domain.Entities;

/// <summary>
/// Represents a target Job Description associated with a candidate,
/// containing raw requirements and AI-extracted technical role criteria.
/// </summary>
public sealed class JobDescription : Entity
{
    public Guid CandidateId { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string? Company { get; private set; }
    public string RawText { get; private set; } = string.Empty;
    public string? Role { get; private set; }
    public string? ResponsibilitiesJson { get; private set; }
    public string? RequiredSkillsJson { get; private set; }
    public int? MinExperienceYears { get; private set; }
    public DateTime UploadedAt { get; private set; } = DateTime.UtcNow;
    public DateTime? AnalyzedAt { get; private set; }

    private JobDescription() { } // EF Core

    public JobDescription(
        Guid candidateId,
        string title,
        string rawText,
        string? company = null)
    {
        if (candidateId == Guid.Empty)
            throw new ArgumentException("CandidateId cannot be empty.", nameof(candidateId));

        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("Title cannot be empty.", nameof(title));

        if (string.IsNullOrWhiteSpace(rawText))
            throw new ArgumentException("RawText cannot be empty.", nameof(rawText));

        CandidateId = candidateId;
        Title = title.Trim();
        RawText = rawText.Trim();
        Company = company?.Trim();
        UploadedAt = DateTime.UtcNow;
    }

    public void RecordAnalysis(
        string? role,
        int? minExperienceYears,
        string? responsibilitiesJson,
        string? requiredSkillsJson)
    {
        Role = role?.Trim();
        MinExperienceYears = minExperienceYears;
        ResponsibilitiesJson = responsibilitiesJson;
        RequiredSkillsJson = requiredSkillsJson;
        AnalyzedAt = DateTime.UtcNow;
        MarkUpdated();
    }
}
