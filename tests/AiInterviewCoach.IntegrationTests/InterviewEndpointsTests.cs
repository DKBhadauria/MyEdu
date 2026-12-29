using System.Net;
using System.Net.Http.Json;
using AiInterviewCoach.Application.Features.Interviews;
using AiInterviewCoach.Domain.Entities;
using AiInterviewCoach.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AiInterviewCoach.IntegrationTests;

public class InterviewEndpointsTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public InterviewEndpointsTests(WebApplicationFactory<Program> factory) => _factory = factory;

    private async Task<HttpClient> LoginAsync(string email, bool seedSkills)
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var login = await client.PostAsync("/api/auth/login", new FormUrlEncodedContent([new("email", email)]));
        var cookie = login.Headers.GetValues("Set-Cookie").First();

        if (seedSkills)
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var c = db.Candidates.First(x => x.Email == email);
            c.UpdateProfile("Tester", 7, "dev");
            c.AddSkill("C#", 7, "Expert");
            c.AddSkill("Azure", 4, "Advanced");
            await db.SaveChangesAsync();
        }

        var authed = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        authed.DefaultRequestHeaders.Add("Cookie", cookie);
        return authed;
    }

    [Fact]
    public async Task Endpoints_RequireAuthentication()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        Assert.NotEqual(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/interviews", new { mode = "QuickPractice" })).StatusCode);
        Assert.NotEqual(HttpStatusCode.OK, (await client.GetAsync("/api/interviews")).StatusCode);
        Assert.NotEqual(HttpStatusCode.OK, (await client.GetAsync($"/api/interviews/{Guid.NewGuid()}")).StatusCode);
    }

    [Fact]
    public async Task FullInterview_StartAnswerFollowUpComplete()
    {
        var client = await LoginAsync($"iv_{Guid.NewGuid():N}@example.com", seedSkills: true);

        var start = await client.PostAsJsonAsync("/api/interviews", new { mode = "QuickPractice", questionCount = 2 });
        start.EnsureSuccessStatusCode();
        var state = (await start.Content.ReadFromJsonAsync<InterviewStateDto>())!;
        Assert.Equal(2, state.PlannedQuestions);
        Assert.NotNull(state.CurrentQuestion);

        var next = await client.GetFromJsonAsync<InterviewStateDto>($"/api/interviews/{state.SessionId}/next-question");
        Assert.Equal(state.CurrentQuestion!.QuestionRowId, next!.CurrentQuestion!.QuestionRowId);

        SubmitAnswerResultDto? last = null;
        var sawFollowUp = false;
        for (var i = 0; i < 6 && state.Status != "Completed"; i++)
        {
            var resp = await client.PostAsJsonAsync($"/api/interviews/{state.SessionId}/answers", new { answer = "It depends on the scenario." });
            resp.EnsureSuccessStatusCode();
            last = await resp.Content.ReadFromJsonAsync<SubmitAnswerResultDto>();
            Assert.NotEmpty(last!.Evaluation.Improvements);
            sawFollowUp |= last.State.CurrentQuestion?.IsFollowUp == true;
            state = last.State;
        }

        Assert.True(sawFollowUp);
        Assert.Equal("Completed", state.Status);
        Assert.NotNull(state.OverallScore);

        var list = await client.GetFromJsonAsync<List<InterviewSummaryDto>>("/api/interviews");
        Assert.Contains(list!, s => s.SessionId == state.SessionId && s.Status == "Completed");

        // Answering a completed interview is a conflict
        var again = await client.PostAsJsonAsync($"/api/interviews/{state.SessionId}/answers", new { answer = "late" });
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task Start_WithoutSkills_ReturnsConflict()
    {
        var client = await LoginAsync($"iv_{Guid.NewGuid():N}@example.com", seedSkills: false);
        var resp = await client.PostAsJsonAsync("/api/interviews", new { mode = "QuickPractice" });
        Assert.Equal(HttpStatusCode.Conflict, resp.StatusCode);
    }

    [Fact]
    public async Task Start_WithBadMode_ReturnsBadRequest()
    {
        var client = await LoginAsync($"iv_{Guid.NewGuid():N}@example.com", seedSkills: true);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/interviews", new { mode = "Nope" })).StatusCode);
    }

    [Fact]
    public async Task CandidateB_CannotReadOrAnswerCandidateAInterview()
    {
        var a = await LoginAsync($"a_{Guid.NewGuid():N}@example.com", seedSkills: true);
        var b = await LoginAsync($"b_{Guid.NewGuid():N}@example.com", seedSkills: true);

        var state = (await (await a.PostAsJsonAsync("/api/interviews", new { mode = "QuickPractice" })).Content.ReadFromJsonAsync<InterviewStateDto>())!;

        Assert.Equal(HttpStatusCode.NotFound, (await b.GetAsync($"/api/interviews/{state.SessionId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.GetAsync($"/api/interviews/{state.SessionId}/next-question")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.PostAsJsonAsync($"/api/interviews/{state.SessionId}/answers", new { answer = "x" })).StatusCode);
        var list = await b.GetFromJsonAsync<List<InterviewSummaryDto>>("/api/interviews");
        Assert.Empty(list!);
    }

    [Fact]
    public async Task EmptyAnswer_ReturnsBadRequest()
    {
        var client = await LoginAsync($"iv_{Guid.NewGuid():N}@example.com", seedSkills: true);
        var state = (await (await client.PostAsJsonAsync("/api/interviews", new { mode = "QuickPractice" })).Content.ReadFromJsonAsync<InterviewStateDto>())!;
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync($"/api/interviews/{state.SessionId}/answers", new { answer = "" })).StatusCode);
    }
}
