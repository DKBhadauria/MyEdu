using AiInterviewCoach.Domain.Questions;

namespace AiInterviewCoach.Application.Features.Questions.Services;

/// <summary>A skill as claimed by the resume (name + optional years / level).</summary>
public sealed record SkillEvidence(string Name, int? Years, string? Level);

/// <summary>What candidate memory says about one technology (score 0-100, mean of recent observations).</summary>
public sealed record TopicSignal(double Score, string Trend, bool IsWeak, bool IsStrong);

/// <summary>Adaptive input from candidate memory. Only technologies already evidenced by resume/JD are affected.</summary>
public sealed record AdaptiveContext(
    IReadOnlyDictionary<string, TopicSignal> Topics,
    IReadOnlyList<string> RecentQuestionIds); // newest first

public sealed record QuestionSelectionRequest(
    InterviewMode Mode,
    int? TotalExperienceYears,
    IReadOnlyList<SkillEvidence> ResumeSkills,
    IReadOnlyList<string> JdRequiredSkills,
    string? FocusTechnology = null,
    int? QuestionCount = null,
    IReadOnlySet<string>? ExcludeQuestionIds = null,
    AdaptiveContext? Adaptive = null);

public sealed record TechnologyProfile(
    string Technology,
    double EffectiveYears,
    QuestionDifficulty TargetDifficulty,
    double Weight,
    string Origin,
    string? AdaptiveNote = null,
    string AdaptiveState = "None"); // None | Weak | Strong

public sealed record SelectedQuestion(InterviewQuestion Question, QuestionDifficulty TargetDifficulty, string Reason);

public sealed record QuestionSelectionResult(
    InterviewMode Mode,
    IReadOnlyList<TechnologyProfile> Profile,
    IReadOnlyList<SelectedQuestion> Questions);

public interface IQuestionSelector
{
    QuestionSelectionResult Select(QuestionSelectionRequest request);
}

public static class ExperienceDifficulty
{
    public const int MaxQuestions = 50;

    /// <summary>Years -> difficulty. 0-1 Easy, 1-5 Medium, 5-8 Senior, 8-12 Lead, 12+ Architect.</summary>
    public static QuestionDifficulty FromYears(double years) => years switch
    {
        < 1 => QuestionDifficulty.Easy,
        < 5 => QuestionDifficulty.Medium,
        < 8 => QuestionDifficulty.Senior,
        < 12 => QuestionDifficulty.Lead,
        _ => QuestionDifficulty.Architect
    };

    public static double? YearsFromLevel(string? level) => level?.Trim().ToLowerInvariant() switch
    {
        "beginner" => 0.5,
        "intermediate" => 2,
        "advanced" => 5,
        "expert" => 9,
        _ => null
    };

    public static int DefaultCount(InterviewMode mode) => mode switch
    {
        InterviewMode.QuickPractice => 5,
        InterviewMode.TechnicalInterview => 15,
        InterviewMode.FullMockInterview => 30,
        InterviewMode.ProgrammingRound => 8,
        InterviewMode.SystemDesignRound => 6,
        _ => 8
    };
}

/// <summary>
/// Deterministic, resume-driven question selection. No randomness: the same inputs always give the same output.
/// - Only technologies evidenced by the resume (or required by the JD, or explicitly chosen as focus) are asked about.
/// - Difficulty is driven by technology-specific experience, not just total experience.
/// - Questions are allocated across technologies proportionally to weight (D'Hondt method).
/// </summary>
public sealed class QuestionSelector : IQuestionSelector
{
    private readonly IQuestionBank _bank;

    public QuestionSelector(IQuestionBank bank) => _bank = bank;

    public QuestionSelectionResult Select(QuestionSelectionRequest request)
    {
        var count = Math.Clamp(request.QuestionCount ?? ExperienceDifficulty.DefaultCount(request.Mode), 1, ExperienceDifficulty.MaxQuestions);
        var profile = BuildProfile(request);
        var exclude = request.ExcludeQuestionIds ?? new HashSet<string>();

        // Mode filter + exclusions
        IEnumerable<InterviewQuestion> pool = _bank.All.Where(q => !exclude.Contains(q.QuestionId));
        pool = request.Mode switch
        {
            InterviewMode.ProgrammingRound => pool.Where(q => q.IsCoding),
            InterviewMode.SystemDesignRound => pool.Where(q => q.IsArchitecture),
            _ => pool
        };
        var poolList = pool.ToList();

        // Recent questions are avoided: fresh questions are always preferred; a recent one is only
        // re-asked when a technology has no fresh eligible question left (longest-ago first).
        var recentRank = (request.Adaptive?.RecentQuestionIds ?? [])
            .Select((id, index) => (id, index)).GroupBy(x => x.id).ToDictionary(g => g.Key, g => g.Min(x => x.index));

        // Per-technology ordered candidate lists
        var queues = new Dictionary<string, List<InterviewQuestion>>();
        foreach (var tp in profile)
        {
            var list = Eligible(poolList, tp, recentRank);
            if (list.Count > 0) queues[tp.Technology] = list;
        }

        var activeProfile = profile.Where(p => queues.ContainsKey(p.Technology)).ToList();
        var assigned = activeProfile.ToDictionary(p => p.Technology, _ => 0);
        var picked = new Dictionary<string, List<InterviewQuestion>>();
        var usedCategories = activeProfile.ToDictionary(p => p.Technology, _ => new HashSet<QuestionCategory>());

        void Pick(TechnologyProfile tp)
        {
            var q = queues[tp.Technology];
            var fresh = q.Where(x => !recentRank.ContainsKey(x.QuestionId)).ToList();
            var from = fresh.Count > 0 ? fresh : q;
            var choice = from.FirstOrDefault(x => !usedCategories[tp.Technology].Contains(x.Category)) ?? from[0];
            q.Remove(choice);
            usedCategories[tp.Technology].Add(choice.Category);
            assigned[tp.Technology]++;
            if (!picked.TryGetValue(tp.Technology, out var l)) picked[tp.Technology] = l = [];
            l.Add(choice);
        }

        // Strong areas are still validated: guarantee each weak/strong technology at least one question
        // (weak first), using at most half of the interview for these guaranteed slots.
        var guaranteed = activeProfile.Where(p => p.AdaptiveState != "None")
            .OrderBy(p => p.AdaptiveState == "Weak" ? 0 : 1).ThenByDescending(p => p.Weight)
            .ThenBy(p => p.Technology, StringComparer.Ordinal)
            .Take(Math.Max(1, count / 2)).ToList();
        var used = 0;
        foreach (var tp in guaranteed)
        {
            if (used >= count) break;
            Pick(tp);
            used++;
        }

        for (var i = used; i < count; i++)
        {
            var next = activeProfile
                .Where(p => queues[p.Technology].Count > 0)
                .OrderByDescending(p => p.Weight / (assigned[p.Technology] + 1))
                .ThenBy(p => p.Technology, StringComparer.Ordinal)
                .FirstOrDefault();
            if (next is null) break;
            Pick(next);
        }


        var byTech = activeProfile.ToDictionary(p => p.Technology);
        var selected = picked
            .SelectMany(kv => kv.Value.Select(q => new SelectedQuestion(q, byTech[kv.Key].TargetDifficulty, Explain(byTech[kv.Key], q))))
            .OrderBy(s => s.Question.Difficulty)
            .ThenByDescending(s => byTech[s.Question.Technology].Weight)
            .ThenBy(s => s.Question.QuestionId, StringComparer.Ordinal)
            .ToList();

        return new QuestionSelectionResult(request.Mode, profile, selected);
    }

    private static List<InterviewQuestion> Eligible(List<InterviewQuestion> pool, TechnologyProfile tp, IReadOnlyDictionary<string, int> recentRank)
    {
        var target = tp.TargetDifficulty;
        var forTech = pool.Where(q => q.Technology == tp.Technology
                                      && q.Difficulty <= target
                                      && q.MinimumExperienceYears <= Math.Ceiling(tp.EffectiveYears) + 1)
                          .ToList();

        // Prefer the target level (and one below it); fall back to easier questions only if nothing is close.
        var near = forTech.Where(q => q.Difficulty >= target - 1).ToList();
        var chosen = near.Count > 0 ? near : forTech;

        return chosen
            .OrderBy(q => recentRank.ContainsKey(q.QuestionId) ? 1 : 0)                     // fresh questions first
            .ThenByDescending(q => recentRank.TryGetValue(q.QuestionId, out var r) ? r : 0) // asked longest ago first
            .ThenBy(q => target - q.Difficulty)                                             // closest to target first
            .ThenByDescending(q => q.MinimumExperienceYears)
            .ThenBy(q => q.QuestionId, StringComparer.Ordinal)
            .ToList();
    }

    private static List<TechnologyProfile> BuildProfile(QuestionSelectionRequest r)
    {
        var total = r.TotalExperienceYears ?? 0;
        var jd = r.JdRequiredSkills
            .Select(TechnologyNormalizer.Normalize).Where(t => t is not null).Select(t => t!)
            .ToHashSet(StringComparer.Ordinal);

        // Resume evidence per canonical technology (keep the highest years claimed)
        var resume = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var s in r.ResumeSkills)
        {
            var tech = TechnologyNormalizer.Normalize(s.Name);
            if (tech is null) continue;
            var years = s.Years ?? ExperienceDifficulty.YearsFromLevel(s.Level) ?? Math.Max(1, total / 3.0);
            resume[tech] = resume.TryGetValue(tech, out var existing) ? Math.Max(existing, years) : years;
        }

        // Senior+ candidates get architecture / system-design coverage even if "System Design" is not a listed skill.
        var implicitTech = new HashSet<string>(StringComparer.Ordinal);
        if (total >= 5 && resume.Count > 0 && !resume.ContainsKey("System Design"))
        {
            resume["System Design"] = Math.Max(1, total - 1);
            implicitTech.Add("System Design");
        }

        var profile = new List<TechnologyProfile>();
        foreach (var (tech, years) in resume)
        {
            var inJd = jd.Contains(tech);
            var weight = (1.0 + Math.Min(years, 10) / 5.0) * (inJd ? 1.5 : 1.0);
            var origin = inJd ? "Resume+JD" : implicitTech.Contains(tech) ? "Implicit" : "Resume";
            profile.Add(new TechnologyProfile(tech, years, ExperienceDifficulty.FromYears(years), weight, origin));
        }

        // JD-only technologies: validate lightly at foundational level (capped at Medium).
        foreach (var tech in jd.Where(t => !resume.ContainsKey(t)))
            profile.Add(new TechnologyProfile(tech, 1, QuestionDifficulty.Medium, 0.6, "JD-only"));

        // Adaptive memory: weak areas get more coverage, strong areas are validated at a harder level.
        for (var i = 0; i < profile.Count; i++)
            profile[i] = Adapt(profile[i], r.Adaptive);

        // Explicit technology focus: user's choice overrides evidence rules.
        if (r.Mode == InterviewMode.TechnologyFocus)
        {
            var focus = TechnologyNormalizer.Normalize(r.FocusTechnology);
            if (focus is null) return [];
            var existing = profile.FirstOrDefault(p => p.Technology == focus);
            return [existing ?? new TechnologyProfile(focus, 2, QuestionDifficulty.Medium, 1.0, "Focus")];
        }

        return profile.OrderBy(p => p.Technology, StringComparer.Ordinal).ToList();
    }

    private static TechnologyProfile Adapt(TechnologyProfile tp, AdaptiveContext? ctx)
    {
        if (ctx is null || !ctx.Topics.TryGetValue(tp.Technology, out var s)) return tp;

        if (s.IsWeak)
        {
            var boost = s.Trend == "Declining" ? 2.25 : 2.0;
            return tp with
            {
                Weight = tp.Weight * boost,
                AdaptiveState = "Weak",
                AdaptiveNote = $"Extra coverage: your recent {tp.Technology} average is {s.Score:0}/100."
            };
        }

        if (s.IsStrong)
        {
            // Demonstrated strength: step difficulty up one level (only with >= 3 years of evidence), fewer questions.
            var steppedUp = tp.EffectiveYears >= 3 && tp.TargetDifficulty < QuestionDifficulty.Architect && s.Trend != "Declining";
            return tp with
            {
                Weight = tp.Weight * 0.6,
                TargetDifficulty = steppedUp ? tp.TargetDifficulty + 1 : tp.TargetDifficulty,
                AdaptiveState = "Strong",
                AdaptiveNote = $"Validating a strength: your recent {tp.Technology} average is {s.Score:0}/100" + (steppedUp ? "; difficulty raised one level." : ".")
            };
        }

        return tp;
    }

    private static string Explain(TechnologyProfile tp, InterviewQuestion q) => BaseReason(tp) + (tp.AdaptiveNote is null ? "" : " " + tp.AdaptiveNote);

    private static string BaseReason(TechnologyProfile tp) => tp.Origin switch
    {
        "Resume+JD" => $"Your resume lists {tp.Technology} (about {tp.EffectiveYears:0.#} yrs) and the job description requires it; asked at {tp.TargetDifficulty} level.",
        "Resume" => $"Your resume lists {tp.Technology} (about {tp.EffectiveYears:0.#} yrs); asked at {tp.TargetDifficulty} level.",
        "Implicit" => $"Based on your overall experience (senior level), architecture and system-design depth is validated; asked at {tp.TargetDifficulty} level.",
        "JD-only" => $"The job description requires {tp.Technology}, but I don't see evidence of it in your resume; asked at a foundational level.",
        _ => $"Technology focus: {tp.Technology}."
    };
}
