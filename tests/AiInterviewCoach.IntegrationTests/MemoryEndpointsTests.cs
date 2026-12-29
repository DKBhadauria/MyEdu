using System.Net;
using System.Net.Http.Json;
using AiInterviewCoach.Application.Features.Candidates.DTOs;
using AiInterviewCoach.Application.Features.Interviews;
using AiInterviewCoach.Application.Features.Memory;
using AiInterviewCoach.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AiInterviewCoach.IntegrationTests;

public class MemoryEndpointsTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public MemoryEndpointsTests(WebApplicationFactory<Program> factory) => _factory = factory;

    private async Task<(HttpClient Client, Guid CandidateId)> LoginAsync(string email)
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var login = await client.PostAsync("/api/auth/login", new FormUrlEncodedContent([new("email", email)]));
        var cookie = login.Headers.GetValues("Set-Cookie").First();

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var c = db.Candidates.First(x => x.Email == email);
            c.UpdateProfile("Mem Tester", 7, "dev");
            c.AddSkill("C#", 7, "Expert");
            c.AddSkill("Azure", 4, "Advanced");
            await db.SaveChangesAsync();
        }

        var authed = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        authed.DefaultRequestHeaders.Add("Cookie", cookie);
        var profile = await authed.GetFromJsonAsync<CandidateProfileDto>("/api/candidates/profile");
        return (authed, profile!.CandidateId);
    }

    private static async Task CompleteInterviewAsync(HttpClient client)
    {
        var state = (await (await client.PostAsJsonAsync("/api/interviews", new { mode = "QuickPractice", questionCount = 1 }))
            .Content.ReadFromJsonAsync<InterviewStateDto>())!;
        for (var i = 0; i < 5 && state.Status != "Completed"; i++)
        {
            var r = await client.PostAsJsonAsync($"/api/interviews/{state.SessionId}/answers", new { answer = "It depends on the scenario and trade-offs." });
            r.EnsureSuccessStatusCode();
            state = (await r.Content.ReadFromJsonAsync<SubmitAnswerResultDto>())!.State;
        }
        Assert.Equal("Completed", state.Status);
    }

    [Fact]
    public async Task MemoryEndpoints_RequireAuthentication()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        Assert.NotEqual(HttpStatusCode.OK, (await client.GetAsync($"/api/candidates/{Guid.NewGuid()}/evaluations/last-five")).StatusCode);
    }

    [Fact]
    public async Task CompletedInterviews_AppearInLastFive_AndTrendAndRecommendations_CapAtFive()
    {
        var (client, id) = await LoginAsync($"mem_{Guid.NewGuid():N}@example.com");

        var empty = await client.GetFromJsonAsync<List<EvaluationResponseShape>>($"/api/candidates/{id}/evaluations/last-five");
        Assert.Empty(empty!);

        for (var i = 0; i < 6; i++) await CompleteInterviewAsync(client);

        var last = await client.GetFromJsonAsync<List<EvaluationResponseShape>>($"/api/candidates/{id}/evaluations/last-five");
        Assert.Equal(5, last!.Count);
        Assert.True(last.SequenceEqual(last.OrderByDescending(e => e.EvaluationDate)), "newest first");

        var trend = await client.GetFromJsonAsync<PerformanceTrendResult>($"/api/candidates/{id}/performance-trend");
        Assert.Equal(5, trend!.EvaluationCount);

        var recs = await client.GetFromJsonAsync<List<object>>($"/api/candidates/{id}/recommendations");
        Assert.NotEmpty(recs!);

        var progress = await client.GetAsync($"/api/candidates/{id}/progress");
        progress.EnsureSuccessStatusCode();

        // The 6th interview exists in the primary database even though memory keeps five.
        var all = await client.GetFromJsonAsync<List<InterviewSummaryDto>>("/api/interviews");
        Assert.Equal(6, all!.Count(s => s.Status == "Completed"));
    }

    [Fact]
    public async Task CandidateB_CannotReadCandidateAMemory()
    {
        var (a, aId) = await LoginAsync($"a_{Guid.NewGuid():N}@example.com");
        var (b, _) = await LoginAsync($"b_{Guid.NewGuid():N}@example.com");
        await CompleteInterviewAsync(a);

        foreach (var path in new[] { "progress", "evaluations/last-five", "performance-trend", "recommendations" })
            Assert.Equal(HttpStatusCode.NotFound, (await b.GetAsync($"/api/candidates/{aId}/{path}")).StatusCode);
    }

    private sealed record EvaluationResponseShape(Guid InterviewId, DateTime EvaluationDate, double OverallScore);
}
