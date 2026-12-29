using System.Text.Json;
using AiInterviewCoach.Application.Common.Interfaces;
using AiInterviewCoach.Application.Features.Candidates.DTOs;
using Microsoft.EntityFrameworkCore;

namespace AiInterviewCoach.Application.Features.Candidates.Queries.GetJobDescriptions;

public record GetJobDescriptionsQuery(Guid CandidateId);

public class GetJobDescriptionsQueryHandler
{
    private readonly IAppDbContext _dbContext;

    public GetJobDescriptionsQueryHandler(IAppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<JobDescriptionDto>> HandleAsync(
        GetJobDescriptionsQuery query,
        CancellationToken cancellationToken = default)
    {
        var jds = await _dbContext.JobDescriptions
            .Where(j => j.CandidateId == query.CandidateId)
            .OrderByDescending(j => j.UploadedAt)
            .ToListAsync(cancellationToken);

        return jds.Select(j =>
        {
            var responsibilities = string.IsNullOrEmpty(j.ResponsibilitiesJson)
                ? new List<string>()
                : JsonSerializer.Deserialize<List<string>>(j.ResponsibilitiesJson) ?? new List<string>();

            var skills = string.IsNullOrEmpty(j.RequiredSkillsJson)
                ? new List<string>()
                : JsonSerializer.Deserialize<List<string>>(j.RequiredSkillsJson) ?? new List<string>();

            return new JobDescriptionDto(
                j.Id,
                j.CandidateId,
                j.Title,
                j.Company,
                j.RawText,
                j.Role,
                responsibilities,
                skills,
                j.MinExperienceYears,
                j.UploadedAt,
                j.AnalyzedAt);
        }).ToList();
    }
}
