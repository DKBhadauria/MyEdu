using System.Net;
using System.Net.Http.Json;
using AiInterviewCoach.Application.Features.Questions.Queries;
using AiInterviewCoach.Domain.Entities;
using AiInterviewCoach.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AiInterviewCoach.IntegrationTests;

public class QuestionEndpointsTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public QuestionEndpointsTests(WebApplicationFactory<Program> factory) => _factory = factory;

    private async Task<HttpClient> LoginAsync(string email, Action<Candidate>? seed = null)
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var login = await client.PostAsync("/api/auth/login", new FormUrlEncodedContent([new("email", email)]));
        var cookie = login.Headers.GetValues("Set-Cookie").First();

        if (seed is not null)
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var candidate = db.Candidates.First(c => c.Email == email);
            seed(candidate);
            await db.SaveChangesAsync();
        }

        var authed = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        authed.DefaultRequestHeaders.Add("Cookie", cookie);
        return authed;
    }

    [Fact]
    public async Task Preview_WithoutAuthentication_IsRejected()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var response = await client.PostAsJsonAsync("/api/questions/preview", new { mode = "QuickPractice" });
        Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Preview_ReturnsResumeDrivenQuestions()
    {
        var client = await LoginAsync($"q_{Guid.NewGuid():N}@example.com", c =>
        {
            c.UpdateProfile("Q Tester", 8, "Senior dev");
            c.AddSkill("C#", 8, "Expert");
            c.AddSkill("Azure", 5, "Advanced");
        });

        var response = await client.PostAsJsonAsync("/api/questions/preview", new { mode = "QuickPractice" });
        response.EnsureSuccessStatusCode();
        var set = await response.Content.ReadFromJsonAsync<QuestionSetDto>();

        Assert.NotNull(set);
        Assert.Equal(5, set.Questions.Count);
        Assert.All(set.Questions, q => Assert.Contains(q.Technology, new[] { "C#", "Azure", "System Design" }));
    }

    [Fact]
    public async Task Preview_UnknownMode_ReturnsBadRequest()
    {
        var client = await LoginAsync($"q_{Guid.NewGuid():N}@example.com");
        var response = await client.PostAsJsonAsync("/api/questions/preview", new { mode = "Bogus" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Preview_TechnologyFocusWithoutTechnology_ReturnsBadRequest()
    {
        var client = await LoginAsync($"q_{Guid.NewGuid():N}@example.com");
        var response = await client.PostAsJsonAsync("/api/questions/preview", new { mode = "TechnologyFocus" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Preview_OtherCandidatesJobDescription_ReturnsNotFound()
    {
        var jdId = Guid.Empty;
        var owner = await LoginAsync($"owner_{Guid.NewGuid():N}@example.com");
        var created = await owner.PostAsJsonAsync("/api/candidates/job-descriptions",
            new { title = "Backend", company = "X", rawText = "Requires C# and Azure, 5+ years." });
        created.EnsureSuccessStatusCode();
        jdId = (await created.Content.ReadFromJsonAsync<AiInterviewCoach.Application.Features.Candidates.DTOs.JobDescriptionDto>())!.Id;

        var other = await LoginAsync($"other_{Guid.NewGuid():N}@example.com");
        var response = await other.PostAsJsonAsync("/api/questions/preview", new { mode = "QuickPractice", jobDescriptionId = jdId });
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
