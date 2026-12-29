namespace AiInterviewCoach.Application.Features.Candidates.DTOs;

public record JobDescriptionDto(
    Guid Id,
    Guid CandidateId,
    string Title,
    string? Company,
    string RawText,
    string? Role,
    IReadOnlyList<string> Responsibilities,
    IReadOnlyList<string> RequiredSkills,
    int? MinExperienceYears,
    DateTime UploadedAt,
    DateTime? AnalyzedAt);

public record SkillMatchItemDto(
    string Skill,
    bool Matched,
    string? CandidateLevel,
    int? CandidateYears,
    string Status); // "Strong Match", "Partial Match", "Missing Gap"

public record SkillGapAnalysisDto(
    Guid JobDescriptionId,
    string JobTitle,
    string? Role,
    int? MinExperienceYears,
    int? CandidateExperienceYears,
    bool MeetsExperienceRequirement,
    double MatchScorePercentage,
    IReadOnlyList<SkillMatchItemDto> MatchedSkills,
    IReadOnlyList<SkillMatchItemDto> MissingSkills,
    IReadOnlyList<string> CandidateExtraSkills,
    IReadOnlyList<string> KeyRecommendations);

public record SubmitJobDescriptionRequest(
    string Title,
    string? Company,
    string RawText);
