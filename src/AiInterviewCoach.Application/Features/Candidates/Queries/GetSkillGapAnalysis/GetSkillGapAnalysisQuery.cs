using System.Text.Json;
using AiInterviewCoach.Application.Common.Interfaces;
using AiInterviewCoach.Application.Features.Candidates.DTOs;
using Microsoft.EntityFrameworkCore;

namespace AiInterviewCoach.Application.Features.Candidates.Queries.GetSkillGapAnalysis;

public record GetSkillGapAnalysisQuery(Guid CandidateId, Guid JobDescriptionId);

public class GetSkillGapAnalysisQueryHandler
{
    private readonly IAppDbContext _dbContext;
    private readonly IJobDescriptionAnalysisService _jdAnalysisService;

    public GetSkillGapAnalysisQueryHandler(
        IAppDbContext dbContext,
        IJobDescriptionAnalysisService jdAnalysisService)
    {
        _dbContext = dbContext;
        _jdAnalysisService = jdAnalysisService;
    }

    public async Task<SkillGapAnalysisDto> HandleAsync(
        GetSkillGapAnalysisQuery query,
        CancellationToken cancellationToken = default)
    {
        var candidate = await _dbContext.Candidates
            .Include(c => c.Skills)
            .FirstOrDefaultAsync(c => c.Id == query.CandidateId, cancellationToken);

        if (candidate is null)
            throw new InvalidOperationException($"Candidate with ID '{query.CandidateId}' not found.");

        var jd = await _dbContext.JobDescriptions
            .FirstOrDefaultAsync(j => j.Id == query.JobDescriptionId && j.CandidateId == query.CandidateId, cancellationToken);

        if (jd is null)
            throw new InvalidOperationException($"Job Description with ID '{query.JobDescriptionId}' not found.");

        var requiredSkills = string.IsNullOrEmpty(jd.RequiredSkillsJson)
            ? (IReadOnlyList<string>)Array.Empty<string>()
            : JsonSerializer.Deserialize<List<string>>(jd.RequiredSkillsJson) ?? (IReadOnlyList<string>)Array.Empty<string>();

        var candidateSkills = candidate.Skills.Select(s => new CandidateSkillDto(
            s.Id,
            s.Name,
            s.Years,
            s.Level)).ToList();

        return _jdAnalysisService.PerformSkillGapAnalysis(
            jd.Id,
            jd.Title,
            jd.Role,
            jd.MinExperienceYears,
            requiredSkills,
            candidate.TotalExperienceYears,
            candidateSkills);
    }
}
