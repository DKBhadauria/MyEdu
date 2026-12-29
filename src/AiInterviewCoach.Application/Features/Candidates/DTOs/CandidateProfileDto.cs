namespace AiInterviewCoach.Application.Features.Candidates.DTOs;

public record CandidateProfileDto(
    Guid CandidateId,
    string VerifiedEmail,
    string? ResumeEmail,
    string? FullName,
    int? TotalExperienceYears,
    string? Summary,
    DateTime? LastActiveAt,
    IReadOnlyList<CandidateSkillDto> Skills);

