using System.Text.Json;
using AiInterviewCoach.Application.Common.Interfaces;
using AiInterviewCoach.Application.Features.Candidates.DTOs;
using AiInterviewCoach.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace AiInterviewCoach.Application.Features.Candidates.Commands.CreateJobDescription;

public record CreateJobDescriptionCommand(
    Guid CandidateId,
    string Title,
    string? Company,
    string RawText);

public class CreateJobDescriptionCommandHandler
{
    private readonly IAppDbContext _dbContext;
    private readonly IJobDescriptionAnalysisService _jdAnalysisService;

    public CreateJobDescriptionCommandHandler(
        IAppDbContext dbContext,
        IJobDescriptionAnalysisService jdAnalysisService)
    {
        _dbContext = dbContext;
        _jdAnalysisService = jdAnalysisService;
    }

    public async Task<JobDescriptionDto> HandleAsync(
        CreateJobDescriptionCommand command,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(command.Title))
            throw new ArgumentException("Job title is required.", nameof(command.Title));

        if (string.IsNullOrWhiteSpace(command.RawText))
            throw new ArgumentException("Job description text is required.", nameof(command.RawText));

        var candidate = await _dbContext.Candidates
            .FirstOrDefaultAsync(c => c.Id == command.CandidateId, cancellationToken);

        if (candidate is null)
            throw new InvalidOperationException($"Candidate with ID '{command.CandidateId}' not found.");

        // Analyze JD with AI
        var analysis = await _jdAnalysisService.AnalyzeJobDescriptionTextAsync(command.RawText, cancellationToken);

        var responsibilitiesJson = JsonSerializer.Serialize(analysis.Responsibilities);
        var requiredSkillsJson = JsonSerializer.Serialize(analysis.RequiredSkills);

        var jd = new JobDescription(
            candidate.Id,
            command.Title,
            command.RawText,
            command.Company);

        jd.RecordAnalysis(
            analysis.Role ?? command.Title,
            analysis.MinExperienceYears,
            responsibilitiesJson,
            requiredSkillsJson);

        // Add directly to DbContext so EF Core tracks it as a new INSERT (avoids concurrency exception)
        await _dbContext.JobDescriptions.AddAsync(jd, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return new JobDescriptionDto(
            jd.Id,
            jd.CandidateId,
            jd.Title,
            jd.Company,
            jd.RawText,
            jd.Role,
            analysis.Responsibilities,
            analysis.RequiredSkills,
            jd.MinExperienceYears,
            jd.UploadedAt,
            jd.AnalyzedAt);
    }
}
