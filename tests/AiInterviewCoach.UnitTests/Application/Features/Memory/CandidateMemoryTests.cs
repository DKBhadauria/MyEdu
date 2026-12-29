using AiInterviewCoach.Application.Common.Interfaces;
using AiInterviewCoach.Application.Features.Memory;
using AiInterviewCoach.Domain.Entities;
using AiInterviewCoach.Domain.Questions;
using AiInterviewCoach.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AiInterviewCoach.UnitTests.Application.Features.Memory;

public class CandidateMemoryTests : IDisposable
{
    private static readonly DateTime T0 = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
    private readonly SqliteConnection _conn = new("Data Source=:memory:");
    private readonly DbContextOptions<CandidateMemoryDbContext> _options;

    public CandidateMemoryTests()
    {
        _conn.Open();
        _options = new DbContextOptionsBuilder<CandidateMemoryDbContext>().UseSqlite(_conn).Options;
        using var db = new CandidateMemoryDbContext(_options);
        db.Database.EnsureCreated();
    }

    public void Dispose() => _conn.Dispose();

    private static CandidateEvaluationMemory Eval(Guid candidate, int n, double overall, DateTime? at = null, Guid? interview = null,
        double? tech = null, double? coding = null, double? sd = null, double? ai = null)
        => new(candidate, interview ?? Guid.NewGuid(), at ?? T0.AddDays(n), overall, tech, coding, null, sd, null, ai, null, null, 5, 3, 1, 1, 600);

    private static MemoryUpdate Update(CandidateEvaluationMemory e, params (string tech, double score)[] topics)
        => new(e, topics.Select(t => new TopicObservation(t.tech, "Practical", t.score, 2, e.EvaluationDate)).ToList(), []);

    private async Task SaveAsync(CandidateEvaluationMemory e, params (string, double)[] topics)
    {
        using var db = new CandidateMemoryDbContext(_options);
        (await new SqliteCandidateMemoryStore(db).SaveCompletedEvaluationAsync(Update(e, topics))).Should().BeTrue();
    }

    // ───── pure rolling-window algorithm ─────

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(1, 1, 0)]
    [InlineData(5, 5, 0)]
    [InlineData(6, 5, 1)]
    [InlineData(10, 5, 5)]
    public void Window_KeepsNewestFive(int count, int expectedKeep, int expectedRemove)
    {
        var c = Guid.NewGuid();
        var all = Enumerable.Range(1, count).Select(i => Eval(c, i, i)).ToList();
        var (keep, remove) = RollingEvaluationWindow.Apply(all);

        keep.Should().HaveCount(expectedKeep);
        remove.Should().HaveCount(expectedRemove);
        if (count >= 6)
        {
            keep.Select(e => e.OverallScore).Should().Equal(count, count - 1, count - 2, count - 3, count - 4); // newest first
            remove.Should().OnlyContain(e => e.OverallScore <= count - 5);
        }
    }

    [Fact]
    public void Window_DuplicateTimestamps_AreDeterministic()
    {
        var c = Guid.NewGuid();
        var all = Enumerable.Range(1, 8).Select(i => Eval(c, 0, i, T0)).ToList();
        var a = RollingEvaluationWindow.Apply(all).Keep.Select(e => e.Id).ToList();
        var b = RollingEvaluationWindow.Apply(all.AsEnumerable().Reverse()).Keep.Select(e => e.Id).ToList();
        a.Should().Equal(b);
        a.Should().HaveCount(5);
    }

    [Fact]
    public void Window_SameInterviewTwice_CountsOnce()
    {
        var c = Guid.NewGuid(); var iv = Guid.NewGuid();
        var (keep, remove) = RollingEvaluationWindow.Apply([Eval(c, 1, 50, interview: iv), Eval(c, 2, 60, interview: iv)]);
        keep.Should().HaveCount(1);
        remove.Should().HaveCount(1);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    [InlineData(double.NaN)]
    public void FailedOrInvalidEvaluation_IsRejected(double score)
    {
        var act = () => Eval(Guid.NewGuid(), 1, score);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    // ───── trends (examples from the specification) ─────

    [Fact]
    public void Trend_OverallSeries_72_75_76_79_82()
    {
        var c = Guid.NewGuid();
        var newestFirst = new[] { 82, 79, 76, 75, 72 }.Select((s, i) => Eval(c, 10 - i, s)).ToList();
        var t = MemoryTrendCalculator.Calculate(newestFirst);
        t.Current.Should().Be(82);
        t.Previous.Should().Be(79);
        t.FiveEvaluationAverage.Should().Be(76.8);
        t.ImprovementPercent.Should().BeApproximately(13.9, 0.1);
        t.Direction.Should().Be("Improving");
        t.Message.Should().Contain("improved");
    }

    [Fact]
    public void Trend_Dimensions_ClassifyStrongImprovement_Weak_And_Strong()
    {
        MemoryTrendCalculator.Classify("System Design", [65, 67, 70, 73, 79]).Classification.Should().Be("StrongImprovement");
        MemoryTrendCalculator.Classify("AI", [55, 57, 59, 61, 60]).Classification.Should().Be("ConsistentWeakness");
        MemoryTrendCalculator.Classify("C#", [88, 90, 91, 92, 93]).Classification.Should().Be("ConsistentStrength");
        MemoryTrendCalculator.Classify("X", [80, 75, 70]).Classification.Should().Be("Declining");
        MemoryTrendCalculator.Classify("X", [70, 71]).Classification.Should().Be("Stable");
        MemoryTrendCalculator.Classify("X", [70]).Classification.Should().Be("Insufficient");
    }

    [Fact]
    public void Trend_AggregatesStrongestImprovement_AndWeakAreas()
    {
        var c = Guid.NewGuid();
        var list = new[]
        {
            Eval(c, 5, 82, tech: 93, sd: 79, ai: 60),
            Eval(c, 4, 79, tech: 92, sd: 73, ai: 61),
            Eval(c, 3, 76, tech: 91, sd: 70, ai: 59),
            Eval(c, 2, 75, tech: 90, sd: 67, ai: 57),
            Eval(c, 1, 72, tech: 88, sd: 65, ai: 55),
        }.ToList();
        var t = MemoryTrendCalculator.Calculate(list);
        t.StrongestImprovement!.Name.Should().Be("System Design");
        t.ConsistentlyWeakAreas.Should().Contain("AI/LLM");
        t.ConsistentlyStrongAreas.Should().Contain("Technical");
    }

    [Fact]
    public void Trend_NoEvaluations_IsEmptyNotError()
    {
        var t = MemoryTrendCalculator.Calculate([]);
        t.EvaluationCount.Should().Be(0);
        t.Current.Should().BeNull();
    }

    // ───── SQLite store ─────

    [Theory]
    [InlineData(1, 1)]
    [InlineData(5, 5)]
    [InlineData(6, 5)]
    [InlineData(10, 5)]
    public async Task Store_RetainsAtMostFive_NewestWin(int count, int expected)
    {
        var c = Guid.NewGuid();
        for (var i = 1; i <= count; i++) await SaveAsync(Eval(c, i, i * 5), ("C#", i * 5));

        using var db = new CandidateMemoryDbContext(_options);
        var store = new SqliteCandidateMemoryStore(db);
        var last = await store.GetLastFiveEvaluationsAsync(c);
        last.Should().HaveCount(expected);
        last[0].OverallScore.Should().Be(count * 5, "newest first");
        (await db.EvaluationMemories.CountAsync(e => e.CandidateId == c)).Should().Be(expected, "older rows are physically removed");
        if (count > 5) last.Select(e => e.OverallScore).Should().NotContain(5);
    }

    [Fact]
    public async Task Store_IsIdempotentPerInterview()
    {
        var c = Guid.NewGuid(); var iv = Guid.NewGuid();
        await SaveAsync(Eval(c, 1, 50, interview: iv));
        using var db = new CandidateMemoryDbContext(_options);
        (await new SqliteCandidateMemoryStore(db).SaveCompletedEvaluationAsync(Update(Eval(c, 2, 90, interview: iv)))).Should().BeFalse();
        (await db.EvaluationMemories.CountAsync(e => e.CandidateId == c)).Should().Be(1);
    }

    [Fact]
    public async Task Store_OlderBackfilledEvaluation_DoesNotDisplaceNewestFive()
    {
        var c = Guid.NewGuid();
        for (var i = 10; i < 15; i++) await SaveAsync(Eval(c, i, i));
        await SaveAsync(Eval(c, 1, 1)); // much older
        using var db = new CandidateMemoryDbContext(_options);
        var last = await new SqliteCandidateMemoryStore(db).GetLastFiveEvaluationsAsync(c);
        last.Select(e => e.OverallScore).Should().Equal(14, 13, 12, 11, 10);
    }

    [Fact]
    public async Task Store_TopicMemory_TracksWeakStrongAndTrend()
    {
        var c = Guid.NewGuid();
        await SaveAsync(Eval(c, 1, 60), ("AI/LLM", 50), ("C#", 90));
        await SaveAsync(Eval(c, 2, 65), ("AI/LLM", 55), ("C#", 92));
        await SaveAsync(Eval(c, 3, 70), ("AI/LLM", 80), ("C#", 85));

        using var db = new CandidateMemoryDbContext(_options);
        var topics = await new SqliteCandidateMemoryStore(db).GetTopicsAsync(c);
        var ai = topics.Single(t => t.Technology == "AI/LLM");
        ai.Score.Should().BeApproximately(61.7, 0.1);
        ai.IsWeakArea.Should().BeTrue();
        ai.Trend.Should().Be("Improving");
        ai.AttemptCount.Should().Be(6);
        ai.RecentScores.Should().Equal(50, 55, 80);
        var cs = topics.Single(t => t.Technology == "C#");
        cs.IsStrongArea.Should().BeTrue();
    }

    [Fact]
    public async Task Store_TopicWindow_IsBoundedToFiveObservations()
    {
        var c = Guid.NewGuid();
        for (var i = 1; i <= 8; i++) await SaveAsync(Eval(c, i, 50), ("SQL", i * 10));
        using var db = new CandidateMemoryDbContext(_options);
        var sql = (await new SqliteCandidateMemoryStore(db).GetTopicsAsync(c)).Single();
        sql.RecentScores.Should().Equal(40, 50, 60, 70, 80);
        sql.Score.Should().Be(60);
    }

    [Fact]
    public async Task Store_DataIsIsolatedPerCandidate()
    {
        var a = Guid.NewGuid(); var b = Guid.NewGuid();
        await SaveAsync(Eval(a, 1, 80), ("C#", 80));
        using var db = new CandidateMemoryDbContext(_options);
        var store = new SqliteCandidateMemoryStore(db);
        (await store.GetLastFiveEvaluationsAsync(b)).Should().BeEmpty();
        (await store.GetTopicsAsync(b)).Should().BeEmpty();
        (await store.GetRecentQuestionIdsAsync(b, 10)).Should().BeEmpty();
        (await store.GetRecommendationsAsync(b)).Should().BeEmpty();
    }

    [Fact]
    public async Task Store_SurvivesRestart_FileDatabase()
    {
        var path = Path.Combine(Path.GetTempPath(), $"mem_{Guid.NewGuid():N}.db");
        var opts = new DbContextOptionsBuilder<CandidateMemoryDbContext>().UseSqlite($"Data Source={path}").Options;
        var c = Guid.NewGuid();
        try
        {
            using (var db = new CandidateMemoryDbContext(opts))
            {
                await db.Database.EnsureCreatedAsync();
                await new SqliteCandidateMemoryStore(db).SaveCompletedEvaluationAsync(Update(Eval(c, 1, 77), ("C#", 77)));
            }
            SqliteConnection.ClearAllPools();
            using (var db = new CandidateMemoryDbContext(opts)) // "restart": brand-new context/connection
            {
                var store = new SqliteCandidateMemoryStore(db);
                (await store.GetLastFiveEvaluationsAsync(c)).Single().OverallScore.Should().Be(77);
                (await store.GetTopicsAsync(c)).Should().ContainSingle(t => t.Technology == "C#");
            }
        }
        finally { SqliteConnection.ClearAllPools(); if (File.Exists(path)) File.Delete(path); }
    }

    [Fact]
    public async Task Store_RecentQuestionHistory_IsBounded_AndNewestFirst()
    {
        var c = Guid.NewGuid();
        var qs = Enumerable.Range(0, 230).Select(i => new CandidateQuestionMemory(c, $"q{i}", "C#", "Practical", "Medium", 50, T0.AddMinutes(i))).ToList();
        using var db = new CandidateMemoryDbContext(_options);
        var store = new SqliteCandidateMemoryStore(db);
        await store.SaveCompletedEvaluationAsync(new MemoryUpdate(Eval(c, 1, 50), [], qs));
        (await db.QuestionMemories.CountAsync(q => q.CandidateId == c)).Should().BeLessThanOrEqualTo(SqliteCandidateMemoryStore.MaxQuestionHistory);
        (await store.GetRecentQuestionIdsAsync(c, 3)).Should().Equal("q229", "q228", "q227");
    }

    // ───── service ─────

    [Fact]
    public async Task Service_IncompleteInterview_IsNotRecorded()
    {
        var session = new InterviewSession(Guid.NewGuid(), InterviewMode.QuickPractice, null, null);
        session.AddPlannedQuestion(new AiInterviewCoach.Application.Features.Questions.Services.QuestionBank().All[0], "r");
        using var db = new CandidateMemoryDbContext(_options);
        var svc = new CandidateMemoryService(new SqliteCandidateMemoryStore(db), NullLogger<CandidateMemoryService>.Instance);
        (await svc.RecordCompletedInterviewAsync(session)).Should().BeFalse();
        (await db.EvaluationMemories.CountAsync()).Should().Be(0);
    }

    [Fact]
    public void Recommendations_TargetWeakAreas_AndHandleNoData()
    {
        var c = Guid.NewGuid();
        var weak = new CandidateTopicMemory(c, "AI/LLM"); weak.Observe(40, "AiLlm", 2, T0);
        var strong = new CandidateTopicMemory(c, "C#"); strong.Observe(95, "Practical", 2, T0);
        var recs = RecommendationGenerator.Generate([weak, strong], MemoryTrendCalculator.Calculate([]));
        recs[0].Text.Should().Contain("Practice 3 AI/LLM");
        recs.Should().Contain(r => r.Technology == "C#");

        RecommendationGenerator.Generate([], MemoryTrendCalculator.Calculate([])).Should().HaveCount(1);
    }
}
