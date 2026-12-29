using System.Text.Json;
using AiInterviewCoach.Application.Common.Interfaces;
using AiInterviewCoach.Application.Features.Interviews;
using AiInterviewCoach.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace AiInterviewCoach.Application.Features.Memory;

public sealed record CandidateMemorySnapshot(
    Guid CandidateId,
    IReadOnlyList<CandidateEvaluationMemory> LastFiveEvaluations,
    IReadOnlyList<CandidateTopicMemory> Topics,
    IReadOnlyList<string> WeakAreas,
    IReadOnlyList<string> StrongAreas,
    IReadOnlyList<CandidateRecommendationMemory> Recommendations,
    PerformanceTrendResult Trend);

/// <summary>
/// Turns a completed interview into rolling candidate memory and exposes read models.
/// Depends only on <see cref="ICandidateMemoryStore"/>.
/// </summary>
public sealed class CandidateMemoryService
{
    public const int PassMark = 6; // answers scoring >= 6/10 count as "answered correctly"
    public const int QuestionHistoryForAvoidance = 100;

    private readonly ICandidateMemoryStore _store;
    private readonly ILogger<CandidateMemoryService> _logger;

    public CandidateMemoryService(ICandidateMemoryStore store, ILogger<CandidateMemoryService> logger)
    {
        _store = store;
        _logger = logger;
    }

    /// <summary>Records a completed interview. Incomplete interviews and invalid evaluations are not recorded.</summary>
    public async Task<bool> RecordCompletedInterviewAsync(InterviewSession session, CancellationToken ct = default)
    {
        if (session.Status != InterviewStatus.Completed || session.OverallScore is null || session.CompletedAt is null)
        {
            _logger.LogInformation("Interview {InterviewId} is not completed; memory not updated.", session.Id);
            return false;
        }

        var answered = session.Questions.Where(q => q.AnsweredAt != null && q.Score.HasValue).ToList();
        if (answered.Count == 0) return false;

        var update = BuildUpdate(session, answered);
        var recorded = await _store.SaveCompletedEvaluationAsync(update, ct);
        if (!recorded) return false;

        var snapshot = await GetSnapshotAsync(session.CandidateId, ct);
        var recs = RecommendationGenerator.Generate(snapshot.Topics, snapshot.Trend);
        await _store.ReplaceRecommendationsAsync(session.CandidateId, recs, ct);
        return true;
    }

    public async Task<CandidateMemorySnapshot> GetSnapshotAsync(Guid candidateId, CancellationToken ct = default)
    {
        var last = await _store.GetLastFiveEvaluationsAsync(candidateId, ct);
        var topics = await _store.GetTopicsAsync(candidateId, ct);
        var recs = await _store.GetRecommendationsAsync(candidateId, ct);
        return new CandidateMemorySnapshot(
            candidateId, last, topics,
            topics.Where(t => t.IsWeakArea).OrderBy(t => t.Score).Select(t => t.Technology).ToList(),
            topics.Where(t => t.IsStrongArea).OrderByDescending(t => t.Score).Select(t => t.Technology).ToList(),
            recs, MemoryTrendCalculator.Calculate(last));
    }

    // ───── mapping ─────

    internal static MemoryUpdate BuildUpdate(InterviewSession session, IReadOnlyList<InterviewSessionQuestion> answered)
    {
        var at = session.CompletedAt!.Value;

        var technical = new List<double>(); var coding = new List<double>(); var architecture = new List<double>();
        var systemDesign = new List<double>(); var cloud = new List<double>(); var ai = new List<double>();
        var clarity = new List<double>(); var practical = new List<double>();

        foreach (var q in answered)
        {
            var s = q.Score!.Value * 10;
            foreach (var bucket in Buckets(q, technical, coding, architecture, systemDesign, cloud, ai)) bucket.Add(s);

            var eval = TryReadEvaluation(q.EvaluationJson);
            if (eval is not null) { clarity.Add(eval.Clarity * 10); practical.Add(eval.PracticalExperience * 10); }
        }

        var topics = answered.GroupBy(q => q.Technology, StringComparer.Ordinal)
            .Select(g => new TopicObservation(
                g.Key,
                g.GroupBy(x => x.Category).OrderByDescending(c => c.Count()).ThenBy(c => c.Key, StringComparer.Ordinal).First().Key,
                Math.Round(g.Average(x => x.Score!.Value) * 10, 1), g.Count(), at))
            .OrderBy(t => t.Technology, StringComparer.Ordinal).ToList();

        var evaluation = new CandidateEvaluationMemory(
            session.CandidateId, session.Id, at, session.OverallScore!.Value,
            Avg(technical), Avg(coding), Avg(architecture), Avg(systemDesign), Avg(cloud), Avg(ai),
            Avg(clarity), Avg(practical), // ConfidenceScore uses practical-experience signal as a proxy
            answered.Count, answered.Count(q => q.Score >= PassMark),
            topics.Count(t => t.Score < CandidateTopicMemory.WeakThreshold),
            topics.Count(t => t.Score >= CandidateTopicMemory.StrongThreshold),
            (int)Math.Max(0, (at - session.StartedAt).TotalSeconds));

        var questions = answered.Where(q => !q.IsFollowUp)
            .Select(q => new CandidateQuestionMemory(session.CandidateId, q.QuestionId, q.Technology, q.Category, q.Difficulty, q.Score!.Value * 10, q.AnsweredAt!.Value))
            .ToList();

        return new MemoryUpdate(evaluation, topics, questions);
    }

    private static IEnumerable<List<double>> Buckets(InterviewSessionQuestion q, List<double> technical, List<double> coding,
        List<double> architecture, List<double> systemDesign, List<double> cloud, List<double> ai)
    {
        var set = new HashSet<List<double>>();
        switch (q.Category)
        {
            case "Programming" or "Debugging" or "Optimization": set.Add(coding); break;
            case "Architecture": set.Add(architecture); break;
            case "SystemDesign": set.Add(systemDesign); break;
            case "Cloud": set.Add(cloud); break;
            case "AiLlm" or "Rag" or "AgenticAi": set.Add(ai); break;
            default: set.Add(technical); break;
        }
        if (q.Technology is "AI/LLM" or "RAG" or "AI Agents") set.Add(ai);
        if (q.Technology == "Azure") set.Add(cloud);
        return set;
    }

    private static double? Avg(List<double> v) => v.Count == 0 ? null : Math.Round(v.Average(), 1);

    private static AnswerEvaluationResult? TryReadEvaluation(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonSerializer.Deserialize<AnswerEvaluationResult>(json); }
        catch (JsonException) { return null; }
    }
}
