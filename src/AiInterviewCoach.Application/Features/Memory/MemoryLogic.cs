using AiInterviewCoach.Application.Common.Interfaces;
using AiInterviewCoach.Application.Features.Interviews.Tools;
using AiInterviewCoach.Domain.Entities;

namespace AiInterviewCoach.Application.Features.Memory;

/// <summary>Deterministic rolling-window algorithm: keep the newest <see cref="Size"/> distinct-interview evaluations.</summary>
public static class RollingEvaluationWindow
{
    public const int Size = 5;

    /// <summary>
    /// Orders by EvaluationDate desc, then insertion time desc, then Id desc (total order, so duplicate timestamps are deterministic).
    /// A second record for the same interview is always dropped.
    /// </summary>
    public static (IReadOnlyList<CandidateEvaluationMemory> Keep, IReadOnlyList<CandidateEvaluationMemory> Remove) Apply(
        IEnumerable<CandidateEvaluationMemory> all, int size = Size)
    {
        var ordered = all
            .OrderByDescending(e => e.EvaluationDate)
            .ThenByDescending(e => e.CreatedAt)
            .ThenByDescending(e => e.Id)
            .ToList();

        var seen = new HashSet<Guid>();
        var keep = new List<CandidateEvaluationMemory>();
        var remove = new List<CandidateEvaluationMemory>();
        foreach (var e in ordered)
        {
            if (keep.Count < size && seen.Add(e.InterviewId)) keep.Add(e);
            else remove.Add(e);
        }
        return (keep, remove);
    }
}

public sealed record DimensionTrend(
    string Name,
    IReadOnlyList<double> Series,          // oldest -> newest
    double Current,
    double? Previous,
    double Average,
    double? Delta,                         // newest - oldest
    string Classification);                // ConsistentStrength | ConsistentWeakness | StrongImprovement | Improving | Declining | Stable | Insufficient

public sealed record PerformanceTrendResult(
    int EvaluationCount,
    double? Current,
    double? Previous,
    double? FiveEvaluationAverage,
    double? ImprovementPercent,
    string Direction,
    string Message,
    DimensionTrend? StrongestImprovement,
    IReadOnlyList<string> DecliningAreas,
    IReadOnlyList<string> ConsistentlyWeakAreas,
    IReadOnlyList<string> ConsistentlyStrongAreas,
    IReadOnlyList<DimensionTrend> Dimensions);

public static class MemoryTrendCalculator
{
    public static PerformanceTrendResult Calculate(IReadOnlyList<CandidateEvaluationMemory> newestFirst)
    {
        var overall = PerformanceTrendCalculator.Calculate(newestFirst.Select(e => e.OverallScore).ToList());
        var oldestFirst = newestFirst.Reverse().ToList();

        var dims = new List<DimensionTrend>();
        void Add(string name, Func<CandidateEvaluationMemory, double?> sel)
        {
            var series = oldestFirst.Select(sel).Where(v => v.HasValue).Select(v => v!.Value).ToList();
            if (series.Count > 0) dims.Add(Classify(name, series));
        }
        Add("Overall", e => e.OverallScore);
        Add("Technical", e => e.TechnicalScore);
        Add("Coding", e => e.CodingScore);
        Add("Architecture", e => e.ArchitectureScore);
        Add("System Design", e => e.SystemDesignScore);
        Add("Cloud", e => e.CloudScore);
        Add("AI/LLM", e => e.AiScore);
        Add("Communication", e => e.CommunicationScore);
        Add("Confidence", e => e.ConfidenceScore);

        var skills = dims.Where(d => d.Name != "Overall").ToList();
        var best = skills.Where(d => d.Delta is > 0).OrderByDescending(d => d.Delta).ThenBy(d => d.Name, StringComparer.Ordinal).FirstOrDefault();

        return new PerformanceTrendResult(
            newestFirst.Count, overall.Current, overall.Previous, overall.Average, overall.ImprovementPercent,
            overall.Direction, overall.Message, best,
            skills.Where(d => d.Classification == "Declining").Select(d => d.Name).ToList(),
            skills.Where(d => d.Classification == "ConsistentWeakness").Select(d => d.Name).ToList(),
            skills.Where(d => d.Classification == "ConsistentStrength").Select(d => d.Name).ToList(),
            dims);
    }

    public static DimensionTrend Classify(string name, IReadOnlyList<double> series)
    {
        var current = series[^1];
        double? previous = series.Count > 1 ? series[^2] : null;
        double? delta = series.Count > 1 ? Math.Round(current - series[0], 1) : null;

        string cls;
        if (series.Count >= 3 && series.All(v => v >= CandidateTopicMemory.StrongThreshold)) cls = "ConsistentStrength";
        else if (series.Count >= 3 && series.All(v => v < CandidateTopicMemory.WeakThreshold)) cls = "ConsistentWeakness";
        else if (delta is null) cls = "Insufficient";
        else if (delta >= 10) cls = "StrongImprovement";
        else if (delta >= 3) cls = "Improving";
        else if (delta <= -5) cls = "Declining";
        else cls = "Stable";

        return new DimensionTrend(name, series, current, previous, Math.Round(series.Average(), 1), delta, cls);
    }
}

public static class RecommendationGenerator
{
    public const int MaxRecommendations = 10;

    public static IReadOnlyList<RecommendationItem> Generate(IReadOnlyList<CandidateTopicMemory> topics, PerformanceTrendResult trend)
    {
        var items = new List<RecommendationItem>();
        int P() => items.Count + 1;

        foreach (var t in topics.Where(t => t.IsWeakArea).OrderBy(t => t.Score).ThenBy(t => t.Technology, StringComparer.Ordinal).Take(3))
            items.Add(new RecommendationItem($"Practice 3 {t.Technology} questions; your recent average is {t.Score:0}/100.", t.Technology, P()));

        foreach (var t in topics.Where(t => !t.IsWeakArea && t.Trend == "Declining").OrderBy(t => t.Technology, StringComparer.Ordinal).Take(2))
            items.Add(new RecommendationItem($"Revisit {t.Technology}: your score dropped in your latest interview.", t.Technology, P()));

        foreach (var d in trend.DecliningAreas.Take(2))
            items.Add(new RecommendationItem($"Your {d} score is declining across your last {trend.EvaluationCount} evaluations.", null, P()));

        foreach (var s in topics.Where(t => t.IsStrongArea).OrderByDescending(t => t.Score).ThenBy(t => t.Technology, StringComparer.Ordinal).Take(1))
            items.Add(new RecommendationItem($"Keep {s.Technology} sharp with one validation question per interview.", s.Technology, P()));

        if (items.Count == 0)
            items.Add(new RecommendationItem("Good progress: try a longer mode such as Full Mock Interview to broaden coverage.", null, 1));

        return items.Take(MaxRecommendations).ToList();
    }
}
