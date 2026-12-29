using System.Net;
using System.Net.Http.Json;
using AiInterviewCoach.Application.Features.Candidates.DTOs;
using AiInterviewCoach.Domain.Entities;
using AiInterviewCoach.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AiInterviewCoach.IntegrationTests;

public class JobDescriptionEndpointsTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public JobDescriptionEndpointsTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Post_JobDescription_WithoutAuthentication_ReturnsUnauthorizedOrRedirectOrBadRequest()
    {
        // NOTE: When no auth cookie is present AND antiforgery is disabled,
        // ASP.NET Core cookie auth may redirect or return Unauthorized.
        // A BadRequest can also occur when no request body is sent.
        // The important thing is that the endpoint rejects unauthenticated access.
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        var response = await client.PostAsJsonAsync("/api/candidates/job-descriptions", new SubmitJobDescriptionRequest(
            "Software Architect", "Enterprise Corp", "Requirements: C#, Cloud, Microservices"));

        // Unauthenticated request must NOT return 200 OK (data must be protected)
        Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Post_And_Get_JobDescriptions_WithAuthentication_Succeeds()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        // Step 1: Login via FormUrlEncodedContent as required by AuthEndpoints
        var email = $"jd_test_{Guid.NewGuid():N}@example.com";
        var loginResponse = await client.PostAsync("/api/auth/login", new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("email", email)
        }));
        Assert.Equal(HttpStatusCode.Redirect, loginResponse.StatusCode);

        var cookieHeader = loginResponse.Headers.GetValues("Set-Cookie").FirstOrDefault();
        Assert.NotNull(cookieHeader);

        var authenticatedClient = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
        authenticatedClient.DefaultRequestHeaders.Add("Cookie", cookieHeader);

        // Ensure candidate has skills seeded for skill gap
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var candidate = db.Candidates.FirstOrDefault(c => c.Email == email);
            if (candidate != null)
            {
                candidate.UpdateProfile("JD Tester", 6, "Senior software engineer", null);
                candidate.AddSkill("C#", 5, "Expert");
                candidate.AddSkill("ASP.NET Core", 4, "Advanced");
                await db.SaveChangesAsync();
            }
        }

        // Step 2: Create Job Description
        var jdRequest = new SubmitJobDescriptionRequest(
            "Senior Backend Engineer",
            "Tech Pioneers Inc",
            "We are looking for a Senior Backend Engineer with 5+ years of experience in C#, ASP.NET Core, Docker, and Kubernetes.");

        var postResponse = await authenticatedClient.PostAsJsonAsync("/api/candidates/job-descriptions", jdRequest);
        Assert.Equal(HttpStatusCode.OK, postResponse.StatusCode);

        var createdJd = await postResponse.Content.ReadFromJsonAsync<JobDescriptionDto>();
        Assert.NotNull(createdJd);
        Assert.Equal("Senior Backend Engineer", createdJd.Title);
        Assert.NotEmpty(createdJd.RequiredSkills);

        // Step 3: Get List of Job Descriptions
        var listResponse = await authenticatedClient.GetAsync("/api/candidates/job-descriptions");
        listResponse.EnsureSuccessStatusCode();

        var list = await listResponse.Content.ReadFromJsonAsync<List<JobDescriptionDto>>();
        Assert.NotNull(list);
        Assert.Contains(list, j => j.Id == createdJd.Id);

        // Step 4: Get Skill Gap Analysis
        var gapResponse = await authenticatedClient.GetAsync($"/api/candidates/job-descriptions/{createdJd.Id}/skill-gap");
        gapResponse.EnsureSuccessStatusCode();

        var skillGap = await gapResponse.Content.ReadFromJsonAsync<SkillGapAnalysisDto>();
        Assert.NotNull(skillGap);
        Assert.Equal(createdJd.Id, skillGap.JobDescriptionId);
        Assert.True(skillGap.MatchScorePercentage > 0);
        Assert.Contains(skillGap.MatchedSkills, s => s.Skill.Contains("C#", StringComparison.OrdinalIgnoreCase));
    }
}
