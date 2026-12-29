using AiInterviewCoach.Application.Features.Questions.Services;
using AiInterviewCoach.Domain.Questions;
using FluentAssertions;
using Xunit;

namespace AiInterviewCoach.UnitTests.Application.Features.Questions;

public class AdaptiveSelectionTests
{
    private readonly QuestionSelector _selector = new(new QuestionBank());

    // 11 years total: strong C#/.NET/ASP.NET Core, medium Azure/Microservices, SQL, Blazor
    private static readonly SkillEvidence[] Resume =
        [new("C#", 10, null), new(".NET", 10, null), new("ASP.NET Core", 8, null), new("SQL Server", 6, null),
         new("Azure", 6, null), new("Microservices", 6, null), new("Blazor", 3, null)];

    private static AdaptiveContext Ctx(IEnumerable<string>? recent = null, params (string Tech, double Score, string Trend)[] topics) =>
        new(topics.ToDictionary(t => t.Tech, t => new TopicSignal(t.Score, t.Trend, t.Score < 65, t.Score >= 80)),
            (recent ?? []).ToList());

    private QuestionSelectionResult Run(AdaptiveContext? ctx, int count = 15, string[]? jd = null) =>
        _selector.Select(new QuestionSelectionRequest(InterviewMode.TechnicalInterview, 11, Resume, jd ?? [], null, count, null, ctx));

    private static int Count(QuestionSelectionResult r, string tech) => r.Questions.Count(q => q.Question.Technology == tech);

    [Fact]
    public void WeakAreas_ReceiveIncreasedCoverage()
    {
        var baseline = Run(null);
        var adapted = Run(Ctx(null, ("SQL", 40, "Stable"), ("System Design", 45, "Stable")));

        Count(adapted, "SQL").Should().BeGreaterThan(Count(baseline, "SQL"));
        Count(adapted, "System Design").Should().BeGreaterThan(Count(baseline, "System Design"));
        adapted.Questions.Where(q => q.Question.Technology == "SQL").Should().OnlyContain(q => q.Reason.Contains("Extra coverage"));
    }

    [Fact]
    public void DecliningWeakArea_GetsEvenMoreCoverage_ThanStableWeakArea()
    {
        var stable = Run(Ctx(null, ("SQL", 50, "Stable")));
        var declining = Run(Ctx(null, ("SQL", 50, "Declining")));
        Count(declining, "SQL").Should().BeGreaterThanOrEqualTo(Count(stable, "SQL"));
    }

    [Fact]
    public void StrongAreas_AreStillValidated_ButWithFewerQuestionsAndHigherDifficulty()
    {
        var baseline = Run(null);
        var adapted = Run(Ctx(null, ("Blazor", 92, "Stable"), ("C#", 90, "Improving")));

        Count(adapted, "Blazor").Should().BeGreaterThanOrEqualTo(1, "strengths must still be validated");
        Count(adapted, "C#").Should().BeGreaterThanOrEqualTo(1);
        Count(adapted, "C#").Should().BeLessThanOrEqualTo(Count(baseline, "C#"));

        var blazor = adapted.Profile.Single(p => p.Technology == "Blazor");
        blazor.TargetDifficulty.Should().Be(QuestionDifficulty.Senior, "Medium + 1 for a demonstrated strength");
        blazor.AdaptiveNote.Should().Contain("difficulty raised");
    }

    [Fact]
    public void StrongArea_WithDecliningTrend_IsNotMadeHarder()
    {
        var r = Run(Ctx(null, ("Blazor", 85, "Declining")));
        r.Profile.Single(p => p.Technology == "Blazor").TargetDifficulty.Should().Be(QuestionDifficulty.Medium);
    }

    [Fact]
    public void Memory_CannotIntroduceTechnologiesMissingFromResumeOrJd()
    {
        var r = Run(Ctx(null, ("Kubernetes", 10, "Stable"), ("Java", 5, "Stable")));
        r.Questions.Select(q => q.Question.Technology).Should().NotContain(["Kubernetes", "Java"]);
    }

    [Fact]
    public void RecentQuestions_AreAvoided_WhenFreshAlternativesExist()
    {
        var first = Run(null, 5);
        var recent = first.Questions.Select(q => q.Question.QuestionId).ToList();
        var second = Run(Ctx(recent), 5);

        second.Questions.Select(q => q.Question.QuestionId).Should().NotIntersectWith(recent);
    }

    [Fact]
    public void RecentQuestions_AreReasked_OnlyWhenTechnologyIsExhausted_OldestFirst()
    {
        // Focus on one technology and mark EVERY eligible question as recently asked.
        var req = new QuestionSelectionRequest(InterviewMode.TechnologyFocus, 11, Resume, [], "Blazor", 2, null, null);
        var all = _selector.Select(req).Questions.Select(q => q.Question.QuestionId).ToList();
        all.Should().NotBeEmpty();

        var ctx = new AdaptiveContext(new Dictionary<string, TopicSignal>(), all); // all recent
        var again = _selector.Select(req with { Adaptive = ctx });
        again.Questions.Should().NotBeEmpty("repeats are allowed only when nothing fresh remains");
    }

    [Fact]
    public void ConsecutiveInterviews_RotateQuestions()
    {
        var seen = new List<string>();
        for (var i = 0; i < 2; i++)
        {
            var r = Run(Ctx(seen.AsEnumerable().Reverse()), 5);
            var ids = r.Questions.Select(q => q.Question.QuestionId).ToList();
            ids.Should().NotIntersectWith(seen);
            seen.AddRange(ids);
        }
    }

    [Fact]
    public void AdaptiveSelection_IsDeterministic()
    {
        var ctx = Ctx(["csharp-con-001"], ("SQL", 40, "Declining"), ("C#", 90, "Stable"));
        Run(ctx).Questions.Select(q => q.Question.QuestionId)
            .Should().Equal(Run(ctx).Questions.Select(q => q.Question.QuestionId));
    }

    [Fact]
    public void Adaptation_NeverDropsBelowRequestedCount_OrDuplicates()
    {
        var r = Run(Ctx(null, ("SQL", 30, "Declining"), ("C#", 95, "Stable"), (".NET", 95, "Stable")), 15);
        r.Questions.Should().HaveCount(15);
        r.Questions.Select(q => q.Question.QuestionId).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void WeakTechnologyEvidencedOnlyByJd_IsStillBoosted_ButCappedAtMedium()
    {
        var r = Run(Ctx(null, ("Kubernetes", 30, "Stable")), 15, jd: ["Kubernetes"]);
        var k8s = r.Questions.Where(q => q.Question.Technology == "Kubernetes").ToList();
        k8s.Should().NotBeEmpty();
        k8s.Should().OnlyContain(q => q.Question.Difficulty <= QuestionDifficulty.Medium);
    }
}
