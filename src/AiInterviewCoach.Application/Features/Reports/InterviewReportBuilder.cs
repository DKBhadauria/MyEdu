using AiInterviewCoach.Application.Features.Interviews;
using AiInterviewCoach.Application.Features.Memory;
using AiInterviewCoach.Domain.Entities;
using System.Text.Json;

namespace AiInterviewCoach.Application.Features.Reports;

/// <summary>
/// Builds the interview report deterministically from persisted interview data and the rolling last-five memory.
/// No LLM involved: every statement is derived from stored scores and evaluations (no invented facts).
/// </summary>
public static class InterviewReportBuilder
{
    public const double StrengthThreshold = 75;
    public const double WeaknessThreshold = 60;

    public static InterviewReport Build(InterviewSession session, IReadOnlyList<CandidateEvaluationMemory> storedLastFive, DateTime now)
    {
        if (session.Status != InterviewStatus.Completed || session.OverallScore is null || session.CompletedAt is null)
            throw new InvalidOperationException("A report can only be generated for a completed interview.");

        var answered = session.Questions.Where(q => q.AnsweredAt != null && q.Score.HasValue).OrderBy(q => q.SortKey).ToList();
        if (answered.Count == 0) throw new InvalidOperationException("The interview has no answered questions.");

        var update = CandidateMemoryService.BuildUpdate(session, answered);
        var evals = answered.Select(q => (Row: q, Eval: ReadEvaluation(q.EvaluationJson))).ToList();

        var categories = Categories(update.Evaluation);
        var techScores = update.Topics.Select(t => new TechnologyScoreItem(t.Technology, t.Score, t.Attempts)).OrderByDescending(t => t.Score).ThenBy(t => t.Technology, StringComparer.Ordinal).ToList();

        var comparison = Compare(session, update.Evaluation, storedLastFive);
        var readiness = Readiness(session.OverallScore.Value, comparison);

        var missed = evals.SelectMany(e => e.Eval?.MissingTopics ?? [])
            .GroupBy(t => t, StringComparer.OrdinalIgnoreCase).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.Key).Take(4).ToList();

        var strengths = Strengths(techScores, categories, evals);
        var weaknesses = Weaknesses(techScores, missed);
        var recs = Recommendations(techScores, missed, evals, readiness);

        var reviews = answered.Select((q, i) => new QuestionReviewItem(
            i + 1, q.Technology, q.Category, q.Difficulty, q.Text, q.Score!.Value, q.IsFollowUp,
            Feedback(evals[i].Eval), evals[i].Eval?.MissingTopics ?? [])).ToList();

        var passed = answered.Count(q => q.Score >= CandidateMemoryService.PassMark);
        var summary = $"You answered {answered.Count} questions in {session.Mode} mode and scored {session.OverallScore:0.#}/100 " +
                      $"({passed} answered well). {comparison.Message} Readiness: {readiness.Label} ({readiness.Score:0}/100).";

        return new InterviewReport(
            session.Id, now, session.Mode.ToString(), session.CompletedAt, update.Evaluation.DurationSeconds, session.OverallScore.Value,
            answered.Count, passed, categories, techScores, strengths, weaknesses, recs, reviews, comparison, readiness, summary);
    }

    // ───── pieces ─────

    private static List<CategoryScoreItem> Categories(CandidateEvaluationMemory e)
    {
        var list = new List<CategoryScoreItem>();
        void Add(string name, double? v) { if (v.HasValue) list.Add(new CategoryScoreItem(name, v.Value)); }
        Add("Technical", e.TechnicalScore); Add("Coding", e.CodingScore); Add("Architecture", e.ArchitectureScore);
        Add("System Design", e.SystemDesignScore); Add("Cloud", e.CloudScore); Add("AI/LLM", e.AiScore);
        Add("Communication", e.CommunicationScore); Add("Confidence", e.ConfidenceScore);
        return list;
    }

    /// <summary>Compares this interview with the rolling window. Works even if memory has not recorded this interview yet.</summary>
    private static LastFiveComparison Compare(InterviewSession session, CandidateEvaluationMemory thisEval, IReadOnlyList<CandidateEvaluationMemory> stored)
    {
        var others = stored.Where(s => s.InterviewId != session.Id).ToList();
        var thisInWindow = stored.FirstOrDefault(s => s.InterviewId == session.Id) ?? thisEval;
        var (keep, _) = RollingEvaluationWindow.Apply(others.Append(thisInWindow));
        var oldestFirst = keep.Reverse().Select(e => e.OverallScore).ToList();

        var previous = keep.Where(e => e.InterviewId != session.Id).Select(e => e.OverallScore).ToList();
        double? prevAvg = previous.Count == 0 ? null : Math.Round(previous.Average(), 1);
        double? delta = prevAvg is null ? null : Math.Round(thisEval.OverallScore - prevAvg.Value, 1);
        var fiveAvg = Math.Round(oldestFirst.Average(), 1);

        var trend = MemoryTrendCalculator.Calculate(keep);
        var message = previous.Count == 0
            ? "This is your first completed interview, so it becomes your baseline."
            : delta >= 3 ? $"This interview is {delta:0.#} points above your previous average ({prevAvg:0.#})."
            : delta <= -3 ? $"This interview is {Math.Abs(delta!.Value):0.#} points below your previous average ({prevAvg:0.#})."
            : $"This interview is in line with your previous average ({prevAvg:0.#}).";
        if (previous.Count >= 2 && trend.Direction is "Improving" or "Declining")
            message += " " + trend.Message;

        return new LastFiveComparison(keep.Count, prevAvg, delta, fiveAvg, previous.Count == 0 ? "Baseline" : trend.Direction, message, oldestFirst);
    }

    /// <summary>Readiness = half this interview, half the last-five average, nudged by trend direction.</summary>
    public static ReadinessAssessment Readiness(double overall, LastFiveComparison c)
    {
        var adj = c.Direction switch { "Improving" => 3.0, "Declining" => -3.0, _ => 0.0 };
        var score = Math.Round(Math.Clamp(0.5 * overall + 0.5 * c.FiveEvaluationAverage + adj, 0, 100), 1);
        var label = score switch
        {
            >= 80 => "Interview ready",
            >= 65 => "Nearly ready",
            >= 50 => "Developing",
            _ => "Needs significant preparation"
        };
        return new ReadinessAssessment(score, label,
            $"50% this interview ({overall:0.#}) + 50% last-{c.EvaluationsInWindow} average ({c.FiveEvaluationAverage:0.#})" +
            (adj != 0 ? $", {(adj > 0 ? "+" : "")}{adj:0} for {c.Direction.ToLowerInvariant()} trend" : string.Empty));
    }

    private static List<string> Strengths(IReadOnlyList<TechnologyScoreItem> techs, IReadOnlyList<CategoryScoreItem> cats,
        List<(InterviewSessionQuestion Row, AnswerEvaluationResult? Eval)> evals)
    {
        var list = techs.Where(t => t.Score >= StrengthThreshold).Take(3).Select(t => $"Strong {t.Technology} ({t.Score:0}/100 across {t.Questions} question(s)).").ToList();
        foreach (var c in cats.Where(c => c.Score >= StrengthThreshold && c.Name is "Communication" or "Coding" or "Architecture" or "System Design").Take(2))
            list.Add($"{c.Name} was a strength this interview ({c.Score:0}/100).");

        var best = evals.Where(e => e.Eval is { Strengths.Count: > 0 }).OrderByDescending(e => e.Row.Score).FirstOrDefault();
        if (best.Eval is not null) list.Add(Trim(best.Eval.Strengths[0], 200));

        if (list.Count == 0) list.Add("You completed the interview and answered every question, which gives a measurable baseline.");
        return list.Distinct().Take(6).ToList();
    }

    private static List<string> Weaknesses(IReadOnlyList<TechnologyScoreItem> techs, IReadOnlyList<string> missed)
    {
        var list = techs.Where(t => t.Score < WeaknessThreshold).OrderBy(t => t.Score).Take(3)
            .Select(t => $"{t.Technology} needs work ({t.Score:0}/100 across {t.Questions} question(s)).").ToList();
        if (missed.Count > 0) list.Add($"Frequently missed concepts: {string.Join(", ", missed)}.");
        if (list.Count == 0) list.Add("No major weaknesses were identified in this interview.");
        return list;
    }

    private static List<string> Recommendations(IReadOnlyList<TechnologyScoreItem> techs, IReadOnlyList<string> missed,
        List<(InterviewSessionQuestion Row, AnswerEvaluationResult? Eval)> evals, ReadinessAssessment readiness)
    {
        var list = new List<string>();
        foreach (var t in techs.Where(t => t.Score < CandidateTopicMemory.WeakThreshold).OrderBy(t => t.Score).Take(3))
            list.Add($"Practice 3 {t.Technology} questions; this interview scored {t.Score:0}/100.");
        foreach (var m in missed.Take(3)) list.Add($"Review: {m}.");

        var refs = evals.SelectMany(e => e.Eval?.StudyReferences ?? [])
            .GroupBy(r => r.DocumentId).Select(g => g.First()).Take(2)
            .Select(r => $"Read \"{r.DocumentName}\"{(r.Section is null ? "" : " > " + r.Section)} in the knowledge base.");
        list.AddRange(refs);

        var weakest = techs.OrderBy(t => t.Score).FirstOrDefault();
        if (readiness.Score < 65 && weakest is not null) list.Add($"Run a Technology Focus round on {weakest.Technology} before your next full interview.");
        else if (readiness.Score >= 80) list.Add("Try a Full Mock Interview to confirm readiness across all topics.");

        if (list.Count == 0) list.Add("Keep practising regularly; try a harder mode to stretch your strongest topics.");
        return list.Distinct().Take(8).ToList();
    }

    private static string Feedback(AnswerEvaluationResult? e)
    {
        if (e is null) return "No evaluation details were stored.";
        var text = e.Improvements.FirstOrDefault() ?? e.Strengths.FirstOrDefault() ?? "Evaluated.";
        return Trim(text, 300);
    }

    private static AnswerEvaluationResult? ReadEvaluation(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonSerializer.Deserialize<AnswerEvaluationResult>(json); }
        catch (JsonException) { return null; }
    }

    private static string Trim(string s, int max) => s.Length <= max ? s : s[..max].TrimEnd() + "...";
}
