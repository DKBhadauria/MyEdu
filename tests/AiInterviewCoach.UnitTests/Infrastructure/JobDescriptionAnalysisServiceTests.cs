using AiInterviewCoach.Application.Common.Interfaces;
using AiInterviewCoach.Application.Common.Models;
using AiInterviewCoach.Application.Features.Candidates.DTOs;
using AiInterviewCoach.Infrastructure.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace AiInterviewCoach.UnitTests.Infrastructure;

public class JobDescriptionAnalysisServiceTests
{
    private readonly Mock<IChatModelService> _mockChatService;
    private readonly JobDescriptionAnalysisService _service;

    public JobDescriptionAnalysisServiceTests()
    {
        _mockChatService = new Mock<IChatModelService>();
        _service = new JobDescriptionAnalysisService(_mockChatService.Object, NullLogger<JobDescriptionAnalysisService>.Instance);
    }

    [Fact]
    public async Task AnalyzeJobDescriptionTextAsync_WithValidJsonOutput_ParsesStructuredResult()
    {
        // Arrange
        var jsonResponse = """
        {
            "role": "Lead .NET Engineer",
            "minExperienceYears": 6,
            "responsibilities": [
                "Design scalable microservices",
                "Mentor junior developers"
            ],
            "requiredSkills": [
                "C#",
                ".NET Core",
                "Docker",
                "Kubernetes",
                "SQL Server"
            ]
        }
        """;

        _mockChatService.Setup(c => c.CompleteAsync(It.IsAny<ChatRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ChatResponse(jsonResponse, "gemini-test", "models/gemini-1.5-flash", 100, 50, true));

        // Act
        var result = await _service.AnalyzeJobDescriptionTextAsync("We are hiring a Lead .NET Engineer with 6+ years experience in C#, Docker...");

        // Assert
        Assert.NotNull(result);
        Assert.Equal("Lead .NET Engineer", result.Role);
        Assert.Equal(6, result.MinExperienceYears);
        Assert.Equal(2, result.Responsibilities.Count);
        Assert.Equal(5, result.RequiredSkills.Count);
        Assert.Contains("C#", result.RequiredSkills);
    }

    [Fact]
    public async Task AnalyzeJobDescriptionTextAsync_WhenLlmFails_FallsBackToHeuristics()
    {
        // Arrange
        _mockChatService.Setup(c => c.CompleteAsync(It.IsAny<ChatRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ChatResponse.Failure("gemini-test", "models/gemini-1.5-flash", "Rate limit exceeded"));

        var sampleJd = """
        Role: Senior Cloud Developer
        Requires 7 years of experience in enterprise development.
        Key requirements:
        - Develop with C# and Azure
        - Strong background in Docker and Microservices
        - Knowledge of SQL Server and Redis
        """;

        // Act
        var result = await _service.AnalyzeJobDescriptionTextAsync(sampleJd);

        // Assert
        Assert.NotNull(result);
        Assert.Equal("Senior Cloud Developer", result.Role);
        Assert.Equal(7, result.MinExperienceYears);
        Assert.Contains(result.RequiredSkills, s => s.Equals("C#", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(result.RequiredSkills, s => s.Equals("Azure", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(result.RequiredSkills, s => s.Equals("Docker", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void PerformSkillGapAnalysis_ComputesAccurateMatchPercentageAndRecommendations()
    {
        // Arrange
        var jdId = Guid.NewGuid();
        var requiredSkills = new[] { "C#", "ASP.NET Core", "SQL Server", "Docker", "Kubernetes" };
        var candidateSkills = new List<CandidateSkillDto>
        {
            new(Guid.NewGuid(), "C#", 5, "Expert"),
            new(Guid.NewGuid(), "ASP.NET Core", 4, "Advanced"),
            new(Guid.NewGuid(), "SQL Server", 3, "Intermediate"),
            new(Guid.NewGuid(), "Python", 2, "Beginner")
        };

        // Act (3 out of 5 matched = 60%)
        var analysis = _service.PerformSkillGapAnalysis(
            jdId,
            "Senior Backend Engineer",
            "Senior Backend Engineer",
            minExperienceYears: 5,
            requiredSkills: requiredSkills,
            candidateExperienceYears: 6,
            candidateSkills: candidateSkills);

        // Assert
        Assert.Equal(jdId, analysis.JobDescriptionId);
        Assert.Equal(60.0, analysis.MatchScorePercentage);
        Assert.True(analysis.MeetsExperienceRequirement);
        Assert.Equal(3, analysis.MatchedSkills.Count);
        Assert.Equal(2, analysis.MissingSkills.Count);
        Assert.Contains(analysis.MissingSkills, m => m.Skill == "Docker");
        Assert.Contains(analysis.MissingSkills, m => m.Skill == "Kubernetes");
        Assert.Contains("Python", analysis.CandidateExtraSkills);
        Assert.NotEmpty(analysis.KeyRecommendations);
    }
}
