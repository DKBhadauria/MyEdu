using System.Text.Json;
using AiInterviewCoach.Application.Common.Interfaces;
using AiInterviewCoach.Application.Features.Interviews.Agent;
using AiInterviewCoach.Application.Features.Interviews.Programming;
using AiInterviewCoach.Application.Features.Questions.Services;
using AiInterviewCoach.Domain.Entities;
using AiInterviewCoach.Application.Features.Memory;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AiInterviewCoach.Application.Features.Interviews.Tools;

/// <summary>Tool: get_candidate_profile</summary>
public sealed class GetCandidateProfileTool(IAppDbContext db) : IAgentTool
{
    public string Name => "get_candidate_profile";
    public string Description => "Returns the candidate's experience and whether a resume exists.";

    public async Task<object?> ExecuteAsync(AgentToolInput input, CancellationToken ct)
    {
        var c = await db.Candidates.AsNoTracking().Include(x => x.Resumes)
            .FirstOrDefaultAsync(x => x.Id == input.CandidateId, ct)
            ?? throw new KeyNotFoundException("Candidate not found.");
        return new CandidateProfileSummary(c.Id, c.FullName, c.TotalExperienceYears, c.Resumes.Count > 0);
    }
}

/// <summary>Tool: analyze_resume — exposes the stored, already-analysed resume skills as interview evidence.</summary>
public sealed class AnalyzeResumeTool(IAppDbContext db) : IAgentTool
{
    public string Name => "analyze_resume";
    public string Description => "Returns skills (with years/level) extracted from the candidate's uploaded resume.";

    public async Task<object?> ExecuteAsync(AgentToolInput input, CancellationToken ct)
    {
        var skills = await db.CandidateSkills.AsNoTracking()
            .Where(s => s.CandidateId == input.CandidateId).ToListAsync(ct);
        return new ResumeEvidence(skills.Select(s => new SkillEvidence(s.Name, s.Years, s.Level)).ToList());
    }
}

/// <summary>Tool: analyze_job_description — returns the stored JD analysis for a JD owned by the candidate.</summary>
public sealed class AnalyzeJobDescriptionTool(IAppDbContext db) : IAgentTool
{
    public string Name => "analyze_job_description";
    public string Description => "Returns required skills extracted from one of the candidate's job descriptions.";

    public async Task<object?> ExecuteAsync(AgentToolInput input, CancellationToken ct)
    {
        var jdId = input.JobDescriptionId ?? throw new ArgumentException("JobDescriptionId is required.");
        var jd = await db.JobDescriptions.AsNoTracking()
            .FirstOrDefaultAsync(j => j.Id == jdId && j.CandidateId == input.CandidateId, ct)
            ?? throw new KeyNotFoundException("Job description not found.");
        var skills = string.IsNullOrEmpty(jd.RequiredSkillsJson) ? [] : JsonSerializer.Deserialize<List<string>>(jd.RequiredSkillsJson) ?? [];
        return new JobDescriptionEvidence(jd.Id, jd.Title, skills);
    }
}

/// <summary>Tool: get_candidate_progress — per-technology performance from the rolling memory store.</summary>
public sealed class GetCandidateProgressTool(IAppDbContext db, ICandidateMemoryStore memory) : IAgentTool
{
    public string Name => "get_candidate_progress";
    public string Description => "Returns completed interview count and per-technology performance (weak/strong areas).";

    public async Task<object?> ExecuteAsync(AgentToolInput input, CancellationToken ct)
    {
        var completed = await db.InterviewSessions.AsNoTracking()
            .Where(s => s.CandidateId == input.CandidateId && s.Status == InterviewStatus.Completed).Select(s => s.OverallScore).ToListAsync(ct);
        if (completed.Count == 0)
            return new CandidateProgress(0, null, [], [], []);

        var topics = await memory.GetTopicsAsync(input.CandidateId, ct);
        var perTech = topics.Select(t => new TechnologyScore(t.Technology, Math.Round(t.Score / 10, 1), t.AttemptCount)).ToList();
        var recentIds = await memory.GetRecentQuestionIdsAsync(input.CandidateId, CandidateMemoryService.QuestionHistoryForAvoidance, ct);
        var recs = (await memory.GetRecommendationsAsync(input.CandidateId, ct)).Select(r => r.Text).ToList();
        var adaptive = new AdaptiveContext(
            topics.ToDictionary(t => t.Technology, t => new TopicSignal(t.Score, t.Trend, t.IsWeakArea, t.IsStrongArea)),
            recentIds);
        return new CandidateProgress(completed.Count, Math.Round(completed.Average(s => s ?? 0), 1), perTech,
            topics.Where(t => t.IsWeakArea).Select(t => t.Technology).ToList(),
            topics.Where(t => t.IsStrongArea).Select(t => t.Technology).ToList(), adaptive, recs);
    }
}

/// <summary>Tool: get_last_five_evaluations — newest first, from the SQLite rolling memory.</summary>
public sealed class GetLastFiveEvaluationsTool(ICandidateMemoryStore memory) : IAgentTool
{
    public string Name => "get_last_five_evaluations";
    public string Description => "Returns the candidate's five most recent completed interview evaluations.";

    public async Task<object?> ExecuteAsync(AgentToolInput input, CancellationToken ct)
    {
        var last = await memory.GetLastFiveEvaluationsAsync(input.CandidateId, ct);
        return (IReadOnlyList<EvaluationSummary>)last
            .Select(e => new EvaluationSummary(e.InterviewId, e.EvaluationDate, e.OverallScore, e.QuestionsAttempted)).ToList();
    }
}

/// <summary>Pure trend maths over overall scores. Input must be ordered newest first.</summary>
public static class PerformanceTrendCalculator
{
    public static PerformanceTrend Calculate(IReadOnlyList<double> newestFirst)
    {
        if (newestFirst.Count == 0)
            return new PerformanceTrend(null, null, null, null, "None", "No completed interviews yet.");

        var current = newestFirst[0];
        var average = Math.Round(newestFirst.Average(), 1);
        if (newestFirst.Count == 1)
            return new PerformanceTrend(current, null, average, null, "Baseline", $"Your first completed interview scored {current:0.#}.");

        var oldest = newestFirst[^1];
        var previous = newestFirst[1];
        double? improvement = oldest == 0 ? null : Math.Round((current - oldest) / oldest * 100, 1);
        var diff = current - oldest;
        var (direction, message) = diff switch
        {
            > 2 => ("Improving", $"Your performance improved across your last {newestFirst.Count} evaluations."),
            < -2 => ("Declining", $"Your performance declined across your last {newestFirst.Count} evaluations."),
            _ => ("Stable", $"Your performance has been stable across your last {newestFirst.Count} evaluations.")
        };
        return new PerformanceTrend(current, previous, average, improvement, direction, message);
    }
}

/// <summary>Tool: calculate_performance_trend</summary>
public sealed class CalculatePerformanceTrendTool(ICandidateMemoryStore memory) : IAgentTool
{
    public string Name => "calculate_performance_trend";
    public string Description => "Calculates current/previous/average/improvement over the last five evaluations.";

    public async Task<object?> ExecuteAsync(AgentToolInput input, CancellationToken ct)
    {
        var last = await memory.GetLastFiveEvaluationsAsync(input.CandidateId, ct);
        return PerformanceTrendCalculator.Calculate(last.Select(e => e.OverallScore).ToList());
    }
}

/// <summary>
/// Tool: create_interview_question. Without a parent question it plans the resume/JD-driven question set;
/// with a parent question + evaluation it creates a sanitized follow-up.
/// </summary>
public sealed class CreateInterviewQuestionTool(IQuestionSelector selector) : IAgentTool
{
    public const int MaxFollowUpLength = 600;
    public string Name => "create_interview_question";
    public string Description => "Selects interview questions from resume/JD evidence, or creates a follow-up for an answered question.";

    public Task<object?> ExecuteAsync(AgentToolInput input, CancellationToken ct)
    {
        if (input.Question is not null && input.Evaluation is not null)
        {
            var text = input.Evaluation.FollowUpQuestion?.Trim();
            if (!input.Evaluation.FollowUpRequired || string.IsNullOrWhiteSpace(text))
                return Task.FromResult<object?>(null);
            if (text.Length > MaxFollowUpLength) text = text[..MaxFollowUpLength];
            return Task.FromResult<object?>(new FollowUpSpec(text, input.Evaluation.MissingTopics));
        }

        var mode = input.Mode ?? throw new ArgumentException("Mode is required.");
        var result = selector.Select(new QuestionSelectionRequest(
            mode, input.TotalExperienceYears, input.Skills ?? [], input.JdSkills ?? [], input.Technology, input.Count, Adaptive: input.Adaptive));
        return Task.FromResult<object?>(result);
    }
}

/// <summary>Tool: evaluate_answer</summary>
public sealed class EvaluateAnswerTool(IAnswerEvaluationService evaluator, IProgrammingEvaluationService programming) : IAgentTool
{
    public string Name => "evaluate_answer";
    public string Description => "Evaluates a candidate's answer (or submitted code) and returns a structured evaluation.";

    public async Task<object?> ExecuteAsync(AgentToolInput input, CancellationToken ct)
    {
        var q = input.Question ?? throw new ArgumentException("Question is required.");

        if (q.IsCodingQuestion)
        {
            // Programming submissions are evaluated by AI / static reasoning only; code is never executed.
            var coding = q.Coding;
            var request = new ProgrammingEvaluationRequest(
                q.Text, q.Technology, q.Difficulty, q.ExpectedTopics, coding?.ExampleInput, coding?.ExpectedOutput, coding?.Constraints,
                ProgrammingLimits.NormalizeLanguage(input.Language, q.Technology), input.AnswerText ?? string.Empty);
            var result = await programming.EvaluateAsync(request, ct);
            return ToAnswerEvaluation(request, result, q.FollowUpTopics);
        }

        return await evaluator.EvaluateAsync(new AnswerEvaluationRequest(
            q.Text, q.Technology, q.Category, q.Difficulty, q.ExpectedTopics, q.FollowUpTopics,
            input.AnswerText ?? string.Empty, q.IsFollowUp), ct);
    }

    /// <summary>Maps the programming evaluation onto the common evaluation contract (single consistent score).</summary>
    public static AnswerEvaluationResult ToAnswerEvaluation(ProgrammingEvaluationRequest request, ProgrammingEvaluationResult e, IReadOnlyList<string> followUpTopics)
    {
        var score = ProgrammingLimits.OverallScore(e.Correctness, e.CodeQuality, e.EdgeCasesHandled.Count, e.EdgeCasesMissing.Count);
        var (follow, followText) = ProgrammingFollowUp.Build(request, e, score, isFollowUp: false, followUpTopics);
        var edge = e.EdgeCasesHandled.Count + e.EdgeCasesMissing.Count == 0 ? 10.0 : 10.0 * e.EdgeCasesHandled.Count / (e.EdgeCasesHandled.Count + e.EdgeCasesMissing.Count);

        var improvements = e.Issues.ToList();
        if (!string.IsNullOrWhiteSpace(e.SuggestedImprovement)) improvements.Add(e.SuggestedImprovement);

        return new AnswerEvaluationResult(
            score, e.Correctness, Math.Round(edge, 1), e.CodeQuality, Math.Round((e.Correctness + e.CodeQuality) / 2, 1), e.CodeQuality,
            e.EdgeCasesMissing, e.Strengths, improvements, follow, followText, e.EvaluatedBy, e);
    }
}

/// <summary>
/// Tool: save_candidate_progress. Persists the answer + evaluation, optionally adds a follow-up,
/// completes the interview when finished and marks the next question as asked.
/// </summary>
public sealed class SaveCandidateProgressTool(IAppDbContext db, CandidateMemoryService memory, ILogger<SaveCandidateProgressTool> logger) : IAgentTool
{
    public string Name => "save_candidate_progress";
    public string Description => "Persists interview progress (answers, evaluations, follow-ups, completion).";

    public async Task<object?> ExecuteAsync(AgentToolInput input, CancellationToken ct)
    {
        var session = input.Session ?? throw new ArgumentException("Session is required.");
        if (session.CandidateId != input.CandidateId) throw new UnauthorizedAccessException();

        if (input.Question is not null && input.Evaluation is not null)
        {
            session.RecordAnswer(input.Question, input.AnswerText ?? string.Empty, input.Evaluation.Score,
                JsonSerializer.Serialize(input.Evaluation));
            if (input.FollowUp is not null && session.CanAddFollowUp(input.Question))
                session.AddFollowUp(input.Question, input.FollowUp.Text, input.FollowUp.ExpectedTopics);
        }

        var wasCompleted = session.Status == InterviewStatus.Completed;
        var completed = session.TryComplete();
        var next = session.CurrentQuestion;
        if (next is not null) session.MarkAsked(next);

        // Primary database is authoritative: persist first.
        await db.SaveChangesAsync(ct);

        // Then update rolling memory. A memory-store outage must never break the interview.
        if (completed && !wasCompleted)
        {
            try { await memory.RecordCompletedInterviewAsync(session, ct); }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Failed to update candidate memory for interview {InterviewId}; it can be backfilled later.", session.Id);
            }
        }

        return new SaveProgressResult(completed, next);
    }
}

/// <summary>Tool: search_knowledge_base — retrieves cited study material from the RAG knowledge base (system docs + the candidate's own).</summary>
public sealed class SearchKnowledgeBaseTool(AiInterviewCoach.Application.Features.Knowledge.RagService rag) : IAgentTool
{
    public string Name => "search_knowledge_base";
    public string Description => "Searches the knowledge base and returns cited passages relevant to a topic.";

    public async Task<object?> ExecuteAsync(AgentToolInput input, CancellationToken ct)
    {
        var query = (input.AnswerText ?? string.Empty).Trim();
        if (query.Length > AiInterviewCoach.Application.Features.Knowledge.RagOptions.MaxQueryLength)
            query = query[..AiInterviewCoach.Application.Features.Knowledge.RagOptions.MaxQueryLength];
        return await rag.SearchAsync(input.CandidateId, query, input.Technology, input.Count ?? 2, ct);
    }
}

/// <summary>Tool: generate_interview_report — builds and persists the report for a completed interview.</summary>
public sealed class GenerateInterviewReportTool(AiInterviewCoach.Application.Features.Reports.ReportService reports) : IAgentTool
{
    public string Name => "generate_interview_report";
    public string Description => "Generates (and stores) the interview report for a completed interview.";

    public async Task<object?> ExecuteAsync(AgentToolInput input, CancellationToken ct)
    {
        var session = input.Session ?? throw new ArgumentException("Session is required.");
        return await reports.GetOrGenerateAsync(input.CandidateId, session.Id, ct)
               ?? throw new KeyNotFoundException("Interview not found.");
    }
}
