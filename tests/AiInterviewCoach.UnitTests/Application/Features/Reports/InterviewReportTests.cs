using System.Text.Json;
using AiInterviewCoach.Application.Common.Interfaces;
using AiInterviewCoach.Application.Features.Interviews;
using AiInterviewCoach.Application.Features.Knowledge;
using AiInterviewCoach.Application.Features.Memory;
using AiInterviewCoach.Application.Features.Questions.Services;
using AiInterviewCoach.Application.Features.Reports;
using AiInterviewCoach.Domain.Entities;
using AiInterviewCoach.Domain.Questions;
using AiInterviewCoach.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace AiInterviewCoach.UnitTests.Application.Features.Reports;

public class InterviewReportBuilderTests
{
    private static readonly IReadOnlyList<InterviewQuestion> Bank = new QuestionBank().All;
    private static readonly DateTime T0 = new(2026, 3, 1, 10, 0, 0, DateTimeKind.Utc);

    public sealed record Row(string Tech, double Score, string[]? Missing = null, string? Strength = null, string? Improvement = null, bool Coding = false);

    private static Row R(string tech, double score, string[]? Missing = null, string? Strength = null, string? Improvement = null, bool Coding = false)
        => new(tech, score, Missing, Strength, Improvement, Coding);

    private static InterviewSession CompletedSession(Guid candidate, params Row[] rows)
    {
        var s = new InterviewSession(candidate, InterviewMode.TechnicalInterview, null, null);
        var used = new HashSet<string>();
        var added = new List<(InterviewSessionQuestion Row, Row Spec)>();
        foreach (var spec in rows)
        {
            var q = Bank.First(b => b.Technology == spec.Tech && b.IsCoding == spec.Coding && used.Add(b.QuestionId));
            added.Add((s.AddPlannedQuestion(q, "reason"), spec));
        }
        foreach (var (row, spec) in added)
        {
            var eval = new AnswerEvaluationResult(spec.Score, spec.Score, 6, 8, 6, 5, spec.Missing ?? [],
                spec.Strength is null ? [] : [spec.Strength], spec.Improvement is null ? [] : [spec.Improvement], false, null, "AI");
            s.RecordAnswer(row, "answer", spec.Score, JsonSerializer.Serialize(eval));
        }
        s.TryComplete().Should().BeTrue();
        return s;
    }

    private static CandidateEvaluationMemory Stored(Guid candidate, int day, double overall) =>
        new(candidate, Guid.NewGuid(), T0.AddDays(day), overall, overall, null, null, null, null, null, 80, 70, 5, 3, 0, 0, 300);

    // ───── guards ─────

    [Fact]
    public void IncompleteInterview_CannotProduceAReport()
    {
        var s = new InterviewSession(Guid.NewGuid(), InterviewMode.QuickPractice, null, null);
        s.AddPlannedQuestion(Bank[0], "r");
        var act = () => InterviewReportBuilder.Build(s, [], T0);
        act.Should().Throw<InvalidOperationException>().WithMessage("*completed*");
    }

    // ───── content ─────

    [Fact]
    public void Report_ContainsOverallCategoryAndTechnologyScores()
    {
        var s = CompletedSession(Guid.NewGuid(), R("C#", 9), R("C#", 8, Coding: true), R("SQL", 4), R("Azure", 7));
        var r = InterviewReportBuilder.Build(s, [], T0);

        r.OverallScore.Should().Be(s.OverallScore!.Value);
        r.QuestionsAnswered.Should().Be(4);
        r.QuestionsPassed.Should().Be(3);
        r.CategoryScores.Select(c => c.Name).Should().Contain(["Technical", "Coding", "Communication"]);
        r.CategoryScores.Single(c => c.Name == "Coding").Score.Should().Be(80);
        r.TechnologyScores.Single(t => t.Technology == "SQL").Score.Should().Be(40);
        r.TechnologyScores.Select(t => t.Score).Should().BeInDescendingOrder();
        r.Mode.Should().Be("TechnicalInterview");
        r.Summary.Should().Contain("4 questions").And.Contain($"{s.OverallScore:0.#}/100");
    }

    [Fact]
    public void StrengthsAndWeaknesses_AreDerivedFromScores_NotInvented()
    {
        var s = CompletedSession(Guid.NewGuid(),
            R("C#", 9, Strength: "Explained async state machines clearly."), R("SQL", 3, Missing: ["execution plans", "indexes"]),
            R("Azure", 5, Missing: ["indexes"]));
        var r = InterviewReportBuilder.Build(s, [], T0);

        r.Strengths.Should().Contain(x => x.Contains("Strong C#"));
        r.Strengths.Should().Contain("Explained async state machines clearly.");
        r.Weaknesses.Should().Contain(x => x.Contains("SQL needs work"));
        r.Weaknesses.Should().Contain(x => x.Contains("Frequently missed concepts") && x.Contains("indexes"));
        r.Weaknesses.Should().NotContain(x => x.Contains("C# needs work"));
    }

    [Fact]
    public void Recommendations_TargetWeakTechnologiesAndMissedTopics()
    {
        var s = CompletedSession(Guid.NewGuid(), R("SQL", 3, Missing: ["execution plans"]), R("C#", 9));
        var r = InterviewReportBuilder.Build(s, [], T0);

        r.Recommendations.Should().Contain(x => x.StartsWith("Practice 3 SQL questions"));
        r.Recommendations.Should().Contain("Review: execution plans.");
        r.Recommendations.Should().Contain(x => x.Contains("Technology Focus round on SQL"));
    }

    [Fact]
    public void StudyReferences_AreSurfacedAsRecommendations()
    {
        var s = new InterviewSession(Guid.NewGuid(), InterviewMode.QuickPractice, null, null);
        var row = s.AddPlannedQuestion(Bank.First(b => b.Technology == "Microservices"), "r");
        var citation = new Citation(1, Guid.NewGuid(), "Idempotency and Reliable Messaging", null, "Making consumers idempotent", Guid.NewGuid(), null, "snippet", 0.5);
        var eval = new AnswerEvaluationResult(3, 3, 3, 5, 3, 3, ["idempotency"], [], ["Add idempotency."], false, null, "AI", null, [citation]);
        s.RecordAnswer(row, "a", 3, JsonSerializer.Serialize(eval));
        s.TryComplete();

        InterviewReportBuilder.Build(s, [], T0).Recommendations
            .Should().Contain(x => x.Contains("Idempotency and Reliable Messaging") && x.Contains("Making consumers idempotent"));
    }

    [Fact]
    public void QuestionReviews_AreOrdered_WithFeedbackAndMissingTopics_ButNoAnswerText()
    {
        var s = CompletedSession(Guid.NewGuid(), R("C#", 9, Strength: "Great."), R("SQL", 3, Missing: ["indexes"], Improvement: "You did not address indexes, which matter because scans are slow."));
        var r = InterviewReportBuilder.Build(s, [], T0);

        r.QuestionReviews.Select(q => q.Order).Should().Equal(1, 2);
        var sql = r.QuestionReviews.Single(q => q.Technology == "SQL");
        sql.Feedback.Should().Contain("did not address indexes");
        sql.MissingTopics.Should().Equal("indexes");
        JsonSerializer.Serialize(r).Should().NotContain("\"answer\"", "raw answers/code are not copied into reports");
    }

    // ───── last-five comparison ─────

    [Fact]
    public void FirstInterview_IsBaseline()
    {
        var c = Guid.NewGuid();
        var r = InterviewReportBuilder.Build(CompletedSession(c, R("C#", 7)), [], T0);
        r.Comparison.Direction.Should().Be("Baseline");
        r.Comparison.PreviousAverage.Should().BeNull();
        r.Comparison.EvaluationsInWindow.Should().Be(1);
        r.Comparison.Message.Should().Contain("baseline");
    }

    [Fact]
    public void Comparison_UsesPreviousAverage_AndIncludesCurrentInSeries()
    {
        var c = Guid.NewGuid();
        var stored = new[] { Stored(c, 1, 60), Stored(c, 2, 62), Stored(c, 3, 64), Stored(c, 4, 66) };
        var s = CompletedSession(c, R("C#", 9), R("SQL", 9));   // overall 90
        var r = InterviewReportBuilder.Build(s, stored.Reverse().ToList(), T0);

        r.Comparison.PreviousAverage.Should().Be(63);
        r.Comparison.DeltaVsPreviousAverage.Should().Be(27);
        r.Comparison.OverallSeries.Should().Equal(60, 62, 64, 66, 90);
        r.Comparison.EvaluationsInWindow.Should().Be(5);
        r.Comparison.Direction.Should().Be("Improving");
        r.Comparison.Message.Should().Contain("above your previous average").And.Contain("improved across your last 5");
    }

    [Fact]
    public void Comparison_DoesNotDoubleCount_WhenMemoryAlreadyContainsThisInterview()
    {
        var c = Guid.NewGuid();
        var s = CompletedSession(c, R("C#", 8));
        var self = new CandidateEvaluationMemory(c, s.Id, s.CompletedAt!.Value, s.OverallScore!.Value, null, null, null, null, null, null, null, null, 1, 1, 0, 0, 10);
        var r = InterviewReportBuilder.Build(s, [self, Stored(c, -5, 70)], T0);
        r.Comparison.EvaluationsInWindow.Should().Be(2);
        r.Comparison.OverallSeries.Should().HaveCount(2);
    }

    [Fact]
    public void Comparison_WindowIsCappedAtFive()
    {
        var c = Guid.NewGuid();
        var stored = Enumerable.Range(1, 8).Select(i => Stored(c, i, 50 + i)).Reverse().ToList();
        var r = InterviewReportBuilder.Build(CompletedSession(c, R("C#", 8)), stored, T0);
        r.Comparison.EvaluationsInWindow.Should().Be(5);
        r.Comparison.OverallSeries.Should().HaveCount(5);
    }

    [Fact]
    public void Comparison_Declining_IsReported()
    {
        var c = Guid.NewGuid();
        var stored = new[] { Stored(c, 1, 90), Stored(c, 2, 85) }.Reverse().ToList();
        var r = InterviewReportBuilder.Build(CompletedSession(c, R("C#", 4)), stored, T0);
        r.Comparison.Direction.Should().Be("Declining");
        r.Comparison.Message.Should().Contain("below your previous average");
    }

    // ───── readiness ─────

    [Theory]
    [InlineData(90, 90, "Stable", 90, "Interview ready")]
    [InlineData(70, 70, "Stable", 70, "Nearly ready")]
    [InlineData(55, 55, "Stable", 55, "Developing")]
    [InlineData(30, 30, "Stable", 30, "Needs significant preparation")]
    [InlineData(70, 70, "Improving", 73, "Nearly ready")]
    [InlineData(70, 70, "Declining", 67, "Nearly ready")]
    [InlineData(99, 99, "Improving", 100, "Interview ready")]
    public void Readiness_Formula_AndLabels(double overall, double fiveAvg, string direction, double expected, string label)
    {
        var cmp = new LastFiveComparison(3, 60, 10, fiveAvg, direction, "m", [60, 65, overall]);
        var r = InterviewReportBuilder.Readiness(overall, cmp);
        r.Score.Should().Be(expected);
        r.Label.Should().Be(label);
        r.Basis.Should().Contain("this interview");
    }

    [Fact]
    public void Readiness_BlendsThisInterviewWithLastFiveAverage()
    {
        var cmp = new LastFiveComparison(2, 40, 40, 60, "Stable", "m", [40, 80]);
        InterviewReportBuilder.Readiness(80, cmp).Score.Should().Be(70);
    }

    [Fact]
    public void Report_IsDeterministic()
    {
        var c = Guid.NewGuid();
        var s = CompletedSession(c, R("C#", 9), R("SQL", 3, Missing: ["indexes"]));
        var stored = new[] { Stored(c, 1, 60) };
        JsonSerializer.Serialize(InterviewReportBuilder.Build(s, stored, T0)).Should().Be(JsonSerializer.Serialize(InterviewReportBuilder.Build(s, stored, T0)));
    }
}

public class ReportServiceTests : IDisposable
{
    private readonly SqliteConnection _conn = new("Data Source=:memory:");
    private readonly DbContextOptions<AppDbContext> _options;
    private readonly Mock<ICandidateMemoryStore> _memory = new();
    private static readonly IReadOnlyList<InterviewQuestion> Bank = new QuestionBank().All;

    public ReportServiceTests()
    {
        _conn.Open();
        _options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).Options;
        using var db = new AppDbContext(_options);
        db.Database.EnsureCreated();
        _memory.Setup(m => m.GetLastFiveEvaluationsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
    }

    public void Dispose() => _conn.Dispose();

    private ReportService Service(AppDbContext db) => new(db, _memory.Object, NullLogger<ReportService>.Instance);

    private async Task<(Guid Candidate, Guid Session)> SeedAsync(string email, bool completed = true)
    {
        using var db = new AppDbContext(_options);
        var c = new Candidate(email);
        db.Candidates.Add(c);
        var s = new InterviewSession(c.Id, InterviewMode.QuickPractice, null, null);
        var row = s.AddPlannedQuestion(Bank.First(b => b.Technology == "C#" && !b.IsCoding), "r");
        db.InterviewSessions.Add(s);
        await db.SaveChangesAsync();
        if (completed)
        {
            var current = s.CurrentQuestion!;
            s.RecordAnswer(current, "answer", 8, JsonSerializer.Serialize(new AnswerEvaluationResult(8, 8, 7, 8, 6, 5, [], ["Good depth."], [], false, null, "AI")));
            s.TryComplete();
            await db.SaveChangesAsync();
        }
        return (c.Id, s.Id);
    }

    [Fact]
    public async Task GeneratesPersistsAndReturnsSameReport_Idempotently()
    {
        var (c, s) = await SeedAsync("rep@example.com");
        InterviewReport first, second;
        using (var db = new AppDbContext(_options)) first = (await Service(db).GetOrGenerateAsync(c, s))!;
        using (var db = new AppDbContext(_options)) second = (await Service(db).GetOrGenerateAsync(c, s))!;

        second.GeneratedAt.Should().Be(first.GeneratedAt, "the stored report is returned, not regenerated");
        using var verify = new AppDbContext(_options);
        (await verify.InterviewReports.CountAsync(r => r.InterviewSessionId == s)).Should().Be(1);
        var stored = await verify.InterviewReports.SingleAsync(r => r.InterviewSessionId == s);
        stored.OverallScore.Should().Be(first.OverallScore);
        stored.ReadinessScore.Should().Be(first.Readiness.Score);
        JsonSerializer.Deserialize<InterviewReport>(stored.ReportJson)!.Summary.Should().Be(first.Summary);
    }

    [Fact]
    public async Task OtherCandidate_AndUnknownInterview_AreNotFound()
    {
        var (c, s) = await SeedAsync("owner@example.com");
        using var db = new AppDbContext(_options);
        (await Service(db).GetOrGenerateAsync(Guid.NewGuid(), s)).Should().BeNull();
        (await Service(db).GetOrGenerateAsync(c, Guid.NewGuid())).Should().BeNull();
    }

    [Fact]
    public async Task OtherCandidate_CannotReadAnExistingStoredReport()
    {
        var (c, s) = await SeedAsync("stored@example.com");
        using var db = new AppDbContext(_options);
        await Service(db).GetOrGenerateAsync(c, s);
        (await Service(db).GetOrGenerateAsync(Guid.NewGuid(), s)).Should().BeNull();
    }

    [Fact]
    public async Task IncompleteInterview_HasNoReport()
    {
        var (c, s) = await SeedAsync("incomplete@example.com", completed: false);
        using var db = new AppDbContext(_options);
        await Service(db).Invoking(x => x.GetOrGenerateAsync(c, s)).Should().ThrowAsync<InvalidOperationException>().WithMessage("*not completed*");
        (await db.InterviewReports.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task MemoryOutage_StillGeneratesReport()
    {
        _memory.Setup(m => m.GetLastFiveEvaluationsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("sqlite down"));
        var (c, s) = await SeedAsync("outage@example.com");
        using var db = new AppDbContext(_options);
        var r = await Service(db).GetOrGenerateAsync(c, s);
        r.Should().NotBeNull();
        r!.Comparison.EvaluationsInWindow.Should().Be(1);
    }

    [Fact]
    public async Task List_IsPerCandidate_NewestFirst()
    {
        var (c1, s1) = await SeedAsync("l1@example.com");
        var (c2, s2) = await SeedAsync("l2@example.com");
        using var db = new AppDbContext(_options);
        await Service(db).GetOrGenerateAsync(c1, s1);
        await Service(db).GetOrGenerateAsync(c2, s2);

        var list = await Service(db).ListAsync(c1);
        list.Should().ContainSingle(r => r.InterviewId == s1);
        list.Should().NotContain(r => r.InterviewId == s2);
    }

    [Fact]
    public async Task Database_EnforcesOneReportPerInterview()
    {
        var (c, s) = await SeedAsync("unique@example.com");
        using var db = new AppDbContext(_options);
        db.InterviewReports.Add(new InterviewReportRecord(c, s, 50, 50, "{}"));
        db.InterviewReports.Add(new InterviewReportRecord(c, s, 60, 60, "{}"));
        await db.Invoking(d => d.SaveChangesAsync()).Should().ThrowAsync<DbUpdateException>();
    }
}
