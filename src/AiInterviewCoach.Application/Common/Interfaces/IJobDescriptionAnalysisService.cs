using AiInterviewCoach.Application.Features.Candidates.DTOs;

namespace AiInterviewCoach.Application.Common.Interfaces;

public record JobDescriptionAnalysisResult(
    string? Role,
    int? MinExperienceYears,
    IReadOnlyList<string> Responsibilities,
    IReadOnlyList<string> RequiredSkills);

public interface IJobDescriptionAnalysisService
{
    Task<JobDescriptionAnalysisResult> AnalyzeJobDescriptionTextAsync(string jdText, CancellationToken cancellationToken = default);
    SkillGapAnalysisDto PerformSkillGapAnalysis(
        Guid jobDescriptionId,
        string jobTitle,
        string? role,
        int? minExperienceYears,
        IReadOnlyList<string> requiredSkills,
        int? candidateExperienceYears,
        IReadOnlyList<CandidateSkillDto> candidateSkills);
}
