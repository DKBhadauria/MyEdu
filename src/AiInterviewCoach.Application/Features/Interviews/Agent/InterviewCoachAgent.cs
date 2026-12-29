using System.Diagnostics;
using AiInterviewCoach.Application.Common.Interfaces;
using AiInterviewCoach.Application.Features.Interviews.Programming;
using AiInterviewCoach.Application.Features.Interviews.Tools;
using AiInterviewCoach.Application.Features.Questions.Services;
using AiInterviewCoach.Domain.Entities;
using AiInterviewCoach.Domain.Questions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AiInterviewCoach.Application.Features.Interviews.Agent;

public sealed record StartInterviewRequest(InterviewMode Mode, Guid? JobDescriptionId = null, string? Technology = null, int? QuestionCount = null);

/// <summary>
/// The single Interview Coach Agent. It owns the interview flow and decides which tools to call:
/// tools are only invoked when their result is needed (e.g. no progress/trend tools for a first-time candidate,
/// no JD tool without a JD). A per-run tool-call budget guards against runaway loops.
/// All state lives in the persisted <see cref="InterviewSession"/>, so no context is lost between requests.
/// </summary>
public sealed class InterviewCoachAgent
{
    public const int MaxToolCallsPerRun = 12;
    public const int MaxAnswerLength = 6000;
    public const double StudyMaterialThreshold = 7;

    private readonly IReadOnlyDictionary<string, IAgentTool> _tools;
    private readonly IAppDbContext _db;
    private readonly ILogger<InterviewCoachAgent> _logger;

    public InterviewCoachAgent(IEnumerable<IAgentTool> tools, IAppDbContext db, ILogger<InterviewCoachAgent> logger)
    {
        _tools = tools.ToDictionary(t => t.Name, StringComparer.Ordinal);
        _db = db;
        _logger = logger;
    }

    public async Task<InterviewStateDto> StartInterviewAsync(Guid candidateId, StartInterviewRequest request, CancellationToken ct = default)
    {
        var run = new Run();

        if (request.Mode == InterviewMode.TechnologyFocus && string.IsNullOrWhiteSpace(request.Technology))
            throw new ArgumentException("A technology is required for Technology Focus mode.");

        var profile = await CallAsync<CandidateProfileSummary>(run, "get_candidate_profile", new AgentToolInput(candidateId), ct);
        var resume = await CallAsync<ResumeEvidence>(run, "analyze_resume", new AgentToolInput(candidateId), ct);
        if (resume.Skills.Count == 0)
            throw new InvalidOperationException("No skills found on your profile. Upload a resume or add skills before starting an interview.");

        IReadOnlyList<string> jdSkills = [];
        if (request.JobDescriptionId is not null)
        {
            var jd = await CallAsync<JobDescriptionEvidence>(run, "analyze_job_description",
                new AgentToolInput(candidateId, JobDescriptionId: request.JobDescriptionId), ct);
            jdSkills = jd.RequiredSkills;
        }

        // Progress tools are only useful if the candidate has history.
        var insights = new List<string>();
        AdaptiveContext? adaptive = null;
        try
        {
            var progress = await CallAsync<CandidateProgress>(run, "get_candidate_progress", new AgentToolInput(candidateId), ct);
            if (progress.CompletedInterviews > 0)
            {
                var last = await CallAsync<IReadOnlyList<EvaluationSummary>>(run, "get_last_five_evaluations", new AgentToolInput(candidateId), ct);
                var trend = await CallAsync<PerformanceTrend>(run, "calculate_performance_trend", new AgentToolInput(candidateId), ct);
                adaptive = progress.Adaptive;
                insights.Add(trend.Message);
                if (progress.WeakTechnologies.Count > 0) insights.Add($"Weak areas ({string.Join(", ", progress.WeakTechnologies)}) receive extra coverage in this interview.");
                if (progress.StrongTechnologies.Count > 0) insights.Add($"Strong areas ({string.Join(", ", progress.StrongTechnologies)}) are validated at a higher difficulty.");
                foreach (var rec in (progress.Recommendations ?? []).Take(2)) insights.Add($"Recommended focus: {rec}");
                _logger.LogInformation("Agent context: {Completed} completed interviews, {Last} in last-five window.", progress.CompletedInterviews, last.Count);
            }
        }
        catch (Exception ex) when (ex is not (OperationCanceledException or AgentGuardrailException))
        {
            // Memory is an enhancement: if it is unavailable the interview still starts.
            _logger.LogWarning("Candidate memory unavailable ({Error}); continuing without history.", ex.GetType().Name);
        }

        var plan = await CallAsync<QuestionSelectionResult>(run, "create_interview_question", new AgentToolInput(
            candidateId, Mode: request.Mode, Technology: request.Technology, Count: request.QuestionCount, Adaptive: adaptive,
            TotalExperienceYears: profile.TotalExperienceYears, Skills: resume.Skills, JdSkills: jdSkills), ct);

        if (plan.Questions.Count == 0)
            throw new InvalidOperationException("No suitable questions were found for your profile and selected mode.");

        var session = new InterviewSession(candidateId, request.Mode, request.JobDescriptionId, request.Technology);
        foreach (var sq in plan.Questions) session.AddPlannedQuestion(sq.Question, sq.Reason);
        _db.InterviewSessions.Add(session);

        await CallAsync<SaveProgressResult>(run, "save_candidate_progress", new AgentToolInput(candidateId, Session: session), ct);
        return ToState(session, insights);
    }

    public async Task<InterviewStateDto?> GetStateAsync(Guid candidateId, Guid sessionId, CancellationToken ct = default)
    {
        var session = await LoadAsync(candidateId, sessionId, ct);
        if (session is null) return null;

        // Mark the current question as asked if it has not been yet.
        if (session.CurrentQuestion is { AskedAt: null })
            await CallAsync<SaveProgressResult>(new Run(), "save_candidate_progress", new AgentToolInput(candidateId, Session: session), ct);

        return ToState(session, []);
    }

    public async Task<SubmitAnswerResultDto?> SubmitAnswerAsync(Guid candidateId, Guid sessionId, string answer, CancellationToken ct = default,
        string? language = null, bool requireCode = false)
    {
        if (string.IsNullOrWhiteSpace(answer)) throw new ArgumentException("Answer cannot be empty.");

        var session = await LoadAsync(candidateId, sessionId, ct);
        if (session is null) return null;

        var current = session.CurrentQuestion ?? throw new InvalidOperationException("This interview has no pending question.");
        if (requireCode && !current.IsCodingQuestion)
            throw new InvalidOperationException("The current question is not a programming question.");

        if (current.IsCodingQuestion)
        {
            ProgrammingLimits.Validate(answer);
            ProgrammingLimits.NormalizeLanguage(language, current.Technology); // fail fast on unsupported language
        }
        else if (answer.Length > MaxAnswerLength)
            throw new ArgumentException($"Answer is too long (max {MaxAnswerLength} characters).");

        var run = new Run();

        var evaluation = await CallAsync<AnswerEvaluationResult>(run, "evaluate_answer",
            new AgentToolInput(candidateId, Session: session, Question: current, AnswerText: answer, Language: language), ct);

        // RAG is used only when it adds value: a weak answer gets cited study material for the topics it missed.
        if (evaluation.Score < StudyMaterialThreshold)
        {
            try
            {
                var query = current.Text + (evaluation.MissingTopics.Count > 0 ? " " + string.Join(" ", evaluation.MissingTopics.Take(4)) : string.Empty);
                var found = await CallAsync<AiInterviewCoach.Application.Features.Knowledge.SearchResultDto>(run, "search_knowledge_base",
                    new AgentToolInput(candidateId, Technology: current.Technology, Count: 2, AnswerText: query), ct);
                if (found.Results.Count > 0) evaluation = evaluation with { StudyReferences = found.Results };
            }
            catch (Exception ex) when (ex is not (OperationCanceledException or AgentGuardrailException))
            {
                // The knowledge base is optional; interviews work without it.
                _logger.LogWarning("Knowledge search unavailable ({Error}); continuing without study references.", ex.GetType().Name);
            }
        }

        // Follow-up only when the evaluation asks for one and the budget allows it.
        FollowUpSpec? followUp = null;
        if (evaluation.FollowUpRequired && session.CanAddFollowUp(current))
            followUp = await CallAsync<FollowUpSpec?>(run, "create_interview_question",
                new AgentToolInput(candidateId, Session: session, Question: current, Evaluation: evaluation), ct);

        await CallAsync<SaveProgressResult>(run, "save_candidate_progress", new AgentToolInput(
            candidateId, Session: session, Question: current, AnswerText: answer, Evaluation: evaluation, FollowUp: followUp), ct);

        // Persist the report as soon as the interview completes. Best-effort: it can also be generated on demand.
        if (session.Status == InterviewStatus.Completed)
        {
            try { await CallAsync<AiInterviewCoach.Application.Features.Reports.InterviewReport>(run, "generate_interview_report", new AgentToolInput(candidateId, Session: session), ct); }
            catch (Exception ex) when (ex is not (OperationCanceledException or AgentGuardrailException))
            {
                _logger.LogWarning("Report generation failed ({Error}); it will be generated on demand.", ex.GetType().Name);
            }
        }

        return new SubmitAnswerResultDto(evaluation, ToState(session, []));
    }

    public async Task<IReadOnlyList<InterviewSummaryDto>> ListAsync(Guid candidateId, CancellationToken ct = default)
    {
        var sessions = await _db.InterviewSessions.AsNoTracking().Include(s => s.Questions)
            .Where(s => s.CandidateId == candidateId).ToListAsync(ct);
        return sessions.OrderByDescending(s => s.StartedAt).Take(50)
            .Select(s => new InterviewSummaryDto(s.Id, s.Mode.ToString(), s.Status.ToString(), s.StartedAt, s.CompletedAt,
                s.OverallScore, s.AnsweredMainQuestionCount, s.PlannedQuestionCount)).ToList();
    }

    // ───── helpers ─────

    private Task<InterviewSession?> LoadAsync(Guid candidateId, Guid sessionId, CancellationToken ct) =>
        // The CandidateId filter is the authorization boundary: another candidate's session is "not found".
        _db.InterviewSessions.Include(s => s.Questions)
            .FirstOrDefaultAsync(s => s.Id == sessionId && s.CandidateId == candidateId, ct);

    private static InterviewStateDto ToState(InterviewSession s, IReadOnlyList<string> insights)
    {
        var cur = s.CurrentQuestion;
        return new InterviewStateDto(
            s.Id, s.Mode.ToString(), s.Status.ToString(), s.AnsweredMainQuestionCount, s.PlannedQuestionCount,
            cur is null ? null : new InterviewQuestionDto(cur.Id, cur.Technology, cur.Category, cur.Difficulty, cur.Text, cur.IsFollowUp, cur.Reason, cur.IsCodingQuestion, cur.Coding),
            s.OverallScore, insights, s.Status == InterviewStatus.Completed);
    }

    private sealed class Run { public int ToolCalls; }

    private async Task<T> CallAsync<T>(Run run, string toolName, AgentToolInput input, CancellationToken ct)
    {
        if (++run.ToolCalls > MaxToolCallsPerRun)
            throw new AgentGuardrailException($"Tool-call limit ({MaxToolCallsPerRun}) exceeded.");
        if (!_tools.TryGetValue(toolName, out var tool))
            throw new AgentGuardrailException($"Tool '{toolName}' is not permitted.");

        var sw = Stopwatch.StartNew();
        try
        {
            var result = await tool.ExecuteAsync(input, ct);
            _logger.LogInformation("Agent tool {Tool} succeeded in {Ms} ms (candidate {CandidateId})", toolName, sw.ElapsedMilliseconds, input.CandidateId);
            return (T)result!;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning("Agent tool {Tool} failed after {Ms} ms: {Error}", toolName, sw.ElapsedMilliseconds, ex.GetType().Name);
            throw;
        }
    }
}
