namespace AiInterviewCoach.Application.Features.Candidates.DTOs;

public record CandidateSkillDto(Guid Id, string Name, int? Years, string? Level);

public record SkillInputDto(string Name, int? Years, string? Level);

