using AiInterviewCoach.Application.Features.Candidates.DTOs;

namespace AiInterviewCoach.Application.Common.Interfaces;

public record ResumeAnalysisResult(
    string? FullName,
    string? ResumeEmail,
    int? TotalExperienceYears,
    string? Summary,
    IReadOnlyList<SkillInputDto> Skills);

public interface IResumeAnalysisService
{
    Task<ResumeAnalysisResult> AnalyzeResumeTextAsync(string resumeText, CancellationToken cancellationToken = default);
}
