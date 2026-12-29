using System.Text.Json;
using AiInterviewCoach.Application.Common.Interfaces;
using AiInterviewCoach.Application.Features.Questions.Services;
using AiInterviewCoach.Domain.Questions;
using Microsoft.EntityFrameworkCore;

namespace AiInterviewCoach.Application.Features.Questions.Queries;

public record GenerateQuestionSetQuery(
    Guid CandidateId,
    InterviewMode Mode,
    Guid? JobDescriptionId = null,
    string? FocusTechnology = null,
    int? QuestionCount = null);

public record QuestionDto(
    string QuestionId,
    string Technology,
    string Category,
    string Difficulty,
    int MinimumExperienceYears,
    string Text,
    IReadOnlyList<string> ExpectedTopics,
    IReadOnlyList<string> FollowUpTopics,
    string Source,
    string Reason,
    CodingProblem? Coding);

public record TechnologyProfileDto(string Technology, double EffectiveYears, string TargetDifficulty, double Weight, string Origin);

public record QuestionSetDto(
    string Mode,
    IReadOnlyList<TechnologyProfileDto> TechnologyProfile,
    IReadOnlyList<QuestionDto> Questions);

public class GenerateQuestionSetQueryHandler
{
    private readonly IAppDbContext _db;
    private readonly IQuestionSelector _selector;

    public GenerateQuestionSetQueryHandler(IAppDbContext db, IQuestionSelector selector)
    {
        _db = db;
        _selector = selector;
    }

    public async Task<QuestionSetDto> HandleAsync(GenerateQuestionSetQuery query, CancellationToken ct = default)
    {
        var candidate = await _db.Candidates
            .Include(c => c.Skills)
            .FirstOrDefaultAsync(c => c.Id == query.CandidateId, ct)
            ?? throw new KeyNotFoundException("Candidate not found.");

        IReadOnlyList<string> jdSkills = [];
        if (query.JobDescriptionId is { } jdId)
        {
            // Ownership is enforced here: a JD of another candidate is treated as not found.
            var jd = await _db.JobDescriptions
                .FirstOrDefaultAsync(j => j.Id == jdId && j.CandidateId == query.CandidateId, ct)
                ?? throw new KeyNotFoundException("Job description not found.");

            if (!string.IsNullOrEmpty(jd.RequiredSkillsJson))
                jdSkills = JsonSerializer.Deserialize<List<string>>(jd.RequiredSkillsJson) ?? [];
        }

        if (query.Mode == InterviewMode.TechnologyFocus && string.IsNullOrWhiteSpace(query.FocusTechnology))
            throw new ArgumentException("A technology is required for Technology Focus mode.");

        var request = new QuestionSelectionRequest(
            query.Mode,
            candidate.TotalExperienceYears,
            candidate.Skills.Select(s => new SkillEvidence(s.Name, s.Years, s.Level)).ToList(),
            jdSkills,
            query.FocusTechnology,
            query.QuestionCount);

        var result = _selector.Select(request);

        return new QuestionSetDto(
            result.Mode.ToString(),
            result.Profile.Select(p => new TechnologyProfileDto(p.Technology, Math.Round(p.EffectiveYears, 1), p.TargetDifficulty.ToString(), Math.Round(p.Weight, 2), p.Origin)).ToList(),
            result.Questions.Select(s => new QuestionDto(
                s.Question.QuestionId, s.Question.Technology, s.Question.Category.ToString(), s.Question.Difficulty.ToString(),
                s.Question.MinimumExperienceYears, s.Question.Text, s.Question.ExpectedTopics, s.Question.FollowUpTopics,
                s.Question.Source.ToString(), s.Reason, s.Question.Coding)).ToList());
    }
}
