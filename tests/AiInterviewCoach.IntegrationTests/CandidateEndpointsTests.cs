using System.Net;
using System.Net.Http.Json;
using AiInterviewCoach.Application.Features.Candidates.DTOs;
using AiInterviewCoach.Web.Features.Candidates;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace AiInterviewCoach.IntegrationTests;

public class CandidateEndpointsTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public CandidateEndpointsTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task GetProfile_WithoutAuthentication_ReturnsUnauthorizedOrRedirectToLogin()
    {
        // Arrange
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        // Act
        var response = await client.GetAsync("/api/candidates/profile");

        // Assert: Unauthenticated requests either return 401 Unauthorized or redirect to /login
        Assert.True(
            response.StatusCode == HttpStatusCode.Unauthorized ||
            response.StatusCode == HttpStatusCode.Redirect ||
            response.StatusCode == HttpStatusCode.Found,
            $"Expected 401 or Redirect to /login, but got {response.StatusCode}");
    }

    [Fact]
    public async Task GetAndPutProfile_WithAuthenticatedCandidate_SucceedsAndPersistsChanges()
    {
        // Arrange
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        var email = $"candidate_{Guid.NewGuid():N}@example.com";

        // 1. Authenticate via login endpoint
        var loginContent = new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("email", email)
        });
        var loginResponse = await client.PostAsync("/api/auth/login", loginContent);
        Assert.Equal(HttpStatusCode.Redirect, loginResponse.StatusCode);

        // Extract cookie
        var cookieHeader = loginResponse.Headers.GetValues("Set-Cookie").FirstOrDefault();
        Assert.NotNull(cookieHeader);

        var authenticatedClient = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
        authenticatedClient.DefaultRequestHeaders.Add("Cookie", cookieHeader);

        // 2. GET profile
        var getProfileResponse = await authenticatedClient.GetAsync("/api/candidates/profile");
        Assert.Equal(HttpStatusCode.OK, getProfileResponse.StatusCode);

        var initialProfile = await getProfileResponse.Content.ReadFromJsonAsync<CandidateProfileDto>();
        Assert.NotNull(initialProfile);
        Assert.Equal(email, initialProfile.VerifiedEmail);
        Assert.Null(initialProfile.ResumeEmail);

        // 3. PUT profile update
        var updateRequest = new UpdateProfileRequest(
            FullName: "Ada Lovelace",
            TotalExperienceYears: 8,
            Summary: "Pioneer in computing algorithms and system design.",
            ResumeEmail: "ada.lovelace@example.com",
            Skills: new List<SkillInputDto>
            {
                new("Algorithms", 8, "Expert"),
                new("C#", 4, "Advanced")
            });

        var putResponse = await authenticatedClient.PutAsJsonAsync("/api/candidates/profile", updateRequest);
        Assert.Equal(HttpStatusCode.OK, putResponse.StatusCode);

        var updatedProfile = await putResponse.Content.ReadFromJsonAsync<CandidateProfileDto>();
        Assert.NotNull(updatedProfile);
        Assert.Equal("Ada Lovelace", updatedProfile.FullName);
        Assert.Equal(8, updatedProfile.TotalExperienceYears);
        Assert.Equal("ada.lovelace@example.com", updatedProfile.ResumeEmail);
        Assert.Equal(2, updatedProfile.Skills.Count);
        Assert.Contains(updatedProfile.Skills, s => s.Name == "Algorithms" && s.Level == "Expert");

        // 4. GET again to ensure persistence
        var getAfterUpdateResponse = await authenticatedClient.GetAsync("/api/candidates/profile");
        Assert.Equal(HttpStatusCode.OK, getAfterUpdateResponse.StatusCode);
        var persistedProfile = await getAfterUpdateResponse.Content.ReadFromJsonAsync<CandidateProfileDto>();
        Assert.NotNull(persistedProfile);
        Assert.Equal("Ada Lovelace", persistedProfile.FullName);
        Assert.Equal(2, persistedProfile.Skills.Count);
    }

    [Fact]
    public async Task PutProfile_WithInvalidData_ReturnsBadRequest()
    {
        // Arrange
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        var email = $"invalid_test_{Guid.NewGuid():N}@example.com";
        var loginResponse = await client.PostAsync("/api/auth/login", new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("email", email)
        }));
        var cookieHeader = loginResponse.Headers.GetValues("Set-Cookie").First();

        var authenticatedClient = _factory.CreateClient();
        authenticatedClient.DefaultRequestHeaders.Add("Cookie", cookieHeader);

        // Invalid resume email format
        var badRequest = new UpdateProfileRequest(
            FullName: "Test",
            TotalExperienceYears: 5,
            Summary: "Bio",
            ResumeEmail: "not-an-email",
            Skills: null);

        var response = await authenticatedClient.PutAsJsonAsync("/api/candidates/profile", badRequest);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CandidateData_IsStrictlyIsolatedBetweenSessions()
    {
        // Candidate 1
        var client1 = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var email1 = $"user1_{Guid.NewGuid():N}@example.com";
        var login1 = await client1.PostAsync("/api/auth/login", new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("email", email1)
        }));
        var cookie1 = login1.Headers.GetValues("Set-Cookie").First();

        // Candidate 2
        var client2 = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var email2 = $"user2_{Guid.NewGuid():N}@example.com";
        var login2 = await client2.PostAsync("/api/auth/login", new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("email", email2)
        }));
        var cookie2 = login2.Headers.GetValues("Set-Cookie").First();

        // Update Candidate 1
        var authClient1 = _factory.CreateClient();
        authClient1.DefaultRequestHeaders.Add("Cookie", cookie1);
        await authClient1.PutAsJsonAsync("/api/candidates/profile", new UpdateProfileRequest("User One", 5, "Bio 1", null, null));

        // Update Candidate 2
        var authClient2 = _factory.CreateClient();
        authClient2.DefaultRequestHeaders.Add("Cookie", cookie2);
        await authClient2.PutAsJsonAsync("/api/candidates/profile", new UpdateProfileRequest("User Two", 12, "Bio 2", null, null));

        // Read Candidate 1 Profile
        var p1 = await authClient1.GetFromJsonAsync<CandidateProfileDto>("/api/candidates/profile");
        // Read Candidate 2 Profile
        var p2 = await authClient2.GetFromJsonAsync<CandidateProfileDto>("/api/candidates/profile");

        Assert.NotNull(p1);
        Assert.NotNull(p2);
        Assert.Equal(email1, p1.VerifiedEmail);
        Assert.Equal("User One", p1.FullName);
        Assert.Equal(5, p1.TotalExperienceYears);

        Assert.Equal(email2, p2.VerifiedEmail);
        Assert.Equal("User Two", p2.FullName);
        Assert.Equal(12, p2.TotalExperienceYears);

        Assert.NotEqual(p1.CandidateId, p2.CandidateId);
    }
}
