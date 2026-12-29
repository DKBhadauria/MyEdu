using System.Text.RegularExpressions;

namespace AiInterviewCoach.Application.Features.Interviews.Agent;

/// <summary>
/// Deterministic, topic-coverage based evaluator. Used when the LLM is unavailable, returns malformed output,
/// or when prompt injection is suspected in the candidate's answer. Feedback always explains WHY.
/// </summary>
public static class HeuristicAnswerEvaluator
{
    private static readonly Regex NonWord = new(@"[^a-z0-9#+.]+", RegexOptions.Compiled);

    private static readonly string[] ExperienceMarkers = ["i ", "we ", "in production", "my project", "our ", "i've", "i have", "in my experience"];

    public static AnswerEvaluationResult Evaluate(AnswerEvaluationRequest r, string evaluatedBy = "Heuristic", bool injectionSuspected = false)
    {
        var answer = (r.Answer ?? string.Empty).Trim();
        var lower = answer.ToLowerInvariant();
        var words = lower.Split([' ', '\n', '\t', '\r'], StringSplitOptions.RemoveEmptyEntries).Length;

        var covered = new List<string>();
        var missing = new List<string>();
        foreach (var topic in r.ExpectedTopics)
            (IsCovered(topic, lower) ? covered : missing).Add(topic);

        var total = Math.Max(1, r.ExpectedTopics.Count);
        var coverage = (double)covered.Count / total;
        var lengthFactor = Math.Min(words, 120) / 120.0;

        var score = words == 0 ? 0 : Math.Round(coverage * 8 + lengthFactor * 2);
        if (words > 0 && words < 8) score = Math.Min(score, 2);
        if (injectionSuspected) score = Math.Min(score, 3);
        score = Math.Clamp(score, 0, 10);

        var experience = ExperienceMarkers.Any(lower.Contains) ? Math.Min(10, score + 1) : Math.Max(0, score - 1);
        var sentences = Math.Max(1, Regex.Matches(answer, @"[.!?\n]").Count);
        var clarity = words == 0 ? 0 : Math.Clamp(10 - Math.Abs(words / (double)sentences - 18) / 3, 3, 10);

        var strengths = new List<string>();
        if (covered.Count > 0) strengths.Add($"You addressed {string.Join(", ", covered.Take(4))}, which are key points for this question.");
        if (words >= 60) strengths.Add("Your answer was detailed enough to show depth rather than a one-line definition.");

        var improvements = new List<string>();
        if (missing.Count > 0)
            improvements.Add($"You did not address {string.Join(", ", missing.Take(4))}; interviewers expect these for a {r.Difficulty}-level {r.Technology} question.");
        if (words < 25 && words > 0)
            improvements.Add("The answer is very short. Explain the reasoning and give a concrete example.");
        if (words == 0)
            improvements.Add("No answer was provided.");
        if (injectionSuspected)
            improvements.Add("Your answer contained instructions aimed at the evaluator; they were ignored and the answer was scored on its technical content only.");

        var (followUpRequired, followUp) = BuildFollowUp(r, score, missing);

        return new AnswerEvaluationResult(
            score, score, Math.Round(Math.Min(10, coverage * 6 + lengthFactor * 4)), Math.Round(clarity, 1),
            experience, Math.Round(coverage * 10), missing, strengths, improvements, followUpRequired, followUp, evaluatedBy);
    }

    /// <summary>Strong → deeper question; weak → simpler probe; incomplete → ask about missing concepts.</summary>
    public static (bool Required, string? Question) BuildFollowUp(AnswerEvaluationRequest r, double score, IReadOnlyList<string> missing)
    {
        if (r.IsFollowUp) return (false, null); // never chain follow-ups

        if (score >= 8)
        {
            var deeper = r.FollowUpTopics.FirstOrDefault() ?? r.ExpectedTopics.LastOrDefault();
            return deeper is null ? (false, null)
                : (true, $"That was a strong answer. Going one level deeper: how would you handle {deeper} in this scenario, and what trade-offs would you accept?");
        }
        if (missing.Count == 0) return (false, null);

        return score <= 4
            ? (true, $"Let's simplify. In your own words, what is {missing[0]} and why does it matter for this problem?")
            : (true, $"You covered part of this. How does {missing[0]} apply here, and what could go wrong without it?");
    }

    private static bool IsCovered(string topic, string lowerAnswer)
    {
        var t = topic.ToLowerInvariant();
        if (lowerAnswer.Contains(t)) return true;
        var words = NonWord.Split(t).Where(w => w.Length >= 4).Distinct().ToList();
        if (words.Count == 0) return false;
        var hits = words.Count(w => lowerAnswer.Contains(w[..Math.Min(w.Length, Math.Max(4, w.Length - 2))]));
        return hits * 2 >= words.Count;
    }
}
