using System.Net;
using System.Net.Http.Json;
using AiInterviewCoach.Application.Features.Candidates.DTOs;
using AiInterviewCoach.Application.Features.Interviews;
using AiInterviewCoach.Application.Features.Reports;
using AiInterviewCoach.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AiInterviewCoach.IntegrationTests;

public class ReportEndpointsTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public ReportEndpointsTests(WebApplicationFactory<Program> factory) => _factory = factory;

    private async Task<(HttpClient Client, Guid Id)> LoginAsync(string email)
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var login = await client.PostAsync("/api/auth/login", new FormUrlEncodedContent([new("email", email)]));
        var cookie = login.Headers.GetValues("Set-Cookie").First();
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var c = db.Candidates.First(x => x.Email == email);
            c.UpdateProfile("Reporter", 7, "dev");
            c.AddSkill("C#", 7, "Expert");
            c.AddSkill("Azure", 4, "Advanced");
            c.AddSkill("SQL Server", 5, "Advanced");
            await db.SaveChangesAsync();
        }
        var authed = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        authed.DefaultRequestHeaders.Add("Cookie", cookie);
        var profile = await authed.GetFromJsonAsync<CandidateProfileDto>("/api/candidates/profile");
        return (authed, profile!.CandidateId);
    }

    private static async Task<InterviewStateDto> CompleteAsync(HttpClient client, string answer = "It depends on the scenario and trade-offs.")
    {
        var state = (await (await client.PostAsJsonAsync("/api/interviews", new { mode = "QuickPractice", questionCount = 2 })).Content.ReadFromJsonAsync<InterviewStateDto>())!;
        for (var i = 0; i < 8 && state.Status != "Completed"; i++)
        {
            var r = await client.PostAsJsonAsync($"/api/interviews/{state.SessionId}/answers", new { answer });
            r.EnsureSuccessStatusCode();
            state = (await r.Content.ReadFromJsonAsync<SubmitAnswerResultDto>())!.State;
        }
        Assert.Equal("Completed", state.Status);
        return state;
    }

    [Fact]
    public async Task Endpoints_RequireAuthentication()
    {
        var anon = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        Assert.NotEqual(HttpStatusCode.OK, (await anon.GetAsync($"/api/interviews/{Guid.NewGuid()}/report")).StatusCode);
        Assert.NotEqual(HttpStatusCode.OK, (await anon.GetAsync("/api/reports")).StatusCode);
    }

    [Fact]
    public async Task CompletedInterview_HasPersistedReport_WithAllSections()
    {
        var (client, _) = await LoginAsync($"rep_{Guid.NewGuid():N}@example.com");
        var state = await CompleteAsync(client);
        Assert.True(state.ReportReady);

        var resp = await client.GetAsync($"/api/interviews/{state.SessionId}/report");
        resp.EnsureSuccessStatusCode();
        var report = (await resp.Content.ReadFromJsonAsync<InterviewReport>())!;

        Assert.Equal(state.SessionId, report.InterviewId);
        Assert.Equal(state.OverallScore, report.OverallScore);
        Assert.InRange(report.Readiness.Score, 0, 100);
        Assert.False(string.IsNullOrEmpty(report.Readiness.Label));
        Assert.NotEmpty(report.CategoryScores);
        Assert.NotEmpty(report.TechnologyScores);
        Assert.NotEmpty(report.Strengths);
        Assert.NotEmpty(report.Weaknesses);
        Assert.NotEmpty(report.Recommendations);
        Assert.NotEmpty(report.QuestionReviews);
        Assert.Equal("Baseline", report.Comparison.Direction);
        Assert.False(string.IsNullOrEmpty(report.Summary));

        // Persisted: the second read returns the same stored report
        var again = (await client.GetFromJsonAsync<InterviewReport>($"/api/interviews/{state.SessionId}/report"))!;
        Assert.Equal(report.GeneratedAt, again.GeneratedAt);

        var list = await client.GetFromJsonAsync<List<ReportSummaryDto>>("/api/reports");
        Assert.Contains(list!, r => r.InterviewId == state.SessionId && r.OverallScore == report.OverallScore);
    }

    [Fact]
    public async Task SecondInterview_ReportComparesWithTheFirst()
    {
        var (client, _) = await LoginAsync($"rep_{Guid.NewGuid():N}@example.com");
        await CompleteAsync(client);
        var second = await CompleteAsync(client);

        var report = (await client.GetFromJsonAsync<InterviewReport>($"/api/interviews/{second.SessionId}/report"))!;
        Assert.Equal(2, report.Comparison.EvaluationsInWindow);
        Assert.NotNull(report.Comparison.PreviousAverage);
        Assert.Equal(2, report.Comparison.OverallSeries.Count);
    }

    [Fact]
    public async Task InProgressInterview_HasNoReport()
    {
        var (client, _) = await LoginAsync($"rep_{Guid.NewGuid():N}@example.com");
        var state = (await (await client.PostAsJsonAsync("/api/interviews", new { mode = "QuickPractice", questionCount = 2 })).Content.ReadFromJsonAsync<InterviewStateDto>())!;
        Assert.False(state.ReportReady);
        Assert.Equal(HttpStatusCode.Conflict, (await client.GetAsync($"/api/interviews/{state.SessionId}/report")).StatusCode);
    }

    [Fact]
    public async Task OtherCandidate_CannotReadReport()
    {
        var (a, _) = await LoginAsync($"a_{Guid.NewGuid():N}@example.com");
        var (b, _) = await LoginAsync($"b_{Guid.NewGuid():N}@example.com");
        var state = await CompleteAsync(a);

        Assert.Equal(HttpStatusCode.NotFound, (await b.GetAsync($"/api/interviews/{state.SessionId}/report")).StatusCode);
        Assert.Empty((await b.GetFromJsonAsync<List<ReportSummaryDto>>("/api/reports"))!);
    }

    [Fact]
    public async Task Dashboard_AndReportPage_DisplayTheResults()
    {
        var (client, _) = await LoginAsync($"rep_{Guid.NewGuid():N}@example.com");
        var state = await CompleteAsync(client);

        var dash = await client.GetAsync("/dashboard");
        Assert.Equal(HttpStatusCode.OK, dash.StatusCode);
        var dashHtml = await dash.Content.ReadAsStringAsync();
        Assert.Contains("Last 5 Evaluations", dashHtml);
        Assert.Contains($"/interview/report/{state.SessionId}", dashHtml);

        var page = await client.GetAsync($"/interview/report/{state.SessionId}");
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        var html = await page.Content.ReadAsStringAsync();
        Assert.Contains("Interview readiness", html);
        Assert.Contains("Recommendations", html);
        Assert.Contains("Question review", html);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/interview")).StatusCode);
    }
}
