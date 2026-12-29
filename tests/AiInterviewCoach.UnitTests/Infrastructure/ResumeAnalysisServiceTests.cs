using AiInterviewCoach.Application.Common.Interfaces;
using AiInterviewCoach.Application.Common.Models;
using AiInterviewCoach.Infrastructure.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace AiInterviewCoach.UnitTests.Infrastructure;

public class ResumeAnalysisServiceTests
{
    private readonly NullLogger<ResumeAnalysisService> _logger = NullLogger<ResumeAnalysisService>.Instance;

    [Fact]
    public async Task AnalyzeResumeTextAsync_WithValidJsonResponse_ParsesAllFields()
    {
        // Arrange
        var jsonResponse = """
        {
            "fullName": "Sarah Connor",
            "resumeEmail": "sarah.connor@resistance.org",
            "totalExperienceYears": 8,
            "summary": "Experienced tactical system architect and defense lead.",
            "skills": [
                { "name": "C#", "years": 8, "level": "Expert" },
                { "name": "Docker", "years": 4, "level": "Advanced" }
            ]
        }
        """;

        var mockChat = new Mock<IChatModelService>();
        mockChat.Setup(c => c.CompleteAsync(It.IsAny<ChatRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ChatResponse(jsonResponse, "Mock", "test", 50, 50, true));

        var service = new ResumeAnalysisService(mockChat.Object, _logger);

        // Act
        var result = await service.AnalyzeResumeTextAsync("Resume text for Sarah Connor with email sarah.connor@resistance.org");

        // Assert
        Assert.NotNull(result);
        Assert.Equal("Sarah Connor", result.FullName);
        Assert.Equal("sarah.connor@resistance.org", result.ResumeEmail);
        Assert.Equal(8, result.TotalExperienceYears);
        Assert.Equal("Experienced tactical system architect and defense lead.", result.Summary);
        Assert.Equal(2, result.Skills.Count);
        Assert.Contains(result.Skills, s => s.Name == "C#" && s.Level == "Expert");
    }

    [Fact]
    public async Task AnalyzeResumeTextAsync_WithMarkdownCodeBlocks_CleansAndParsesJson()
    {
        // Arrange
        var markdownJson = """
        ```json
        {
            "fullName": "Kyle Reese",
            "resumeEmail": "kyle@resistance.org",
            "totalExperienceYears": 6,
            "summary": "Communications and field officer.",
            "skills": [
                { "name": "Security", "years": 6, "level": "Expert" }
            ]
        }
        ```
        """;

        var mockChat = new Mock<IChatModelService>();
        mockChat.Setup(c => c.CompleteAsync(It.IsAny<ChatRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ChatResponse(markdownJson, "Mock", "test", 50, 50, true));

        var service = new ResumeAnalysisService(mockChat.Object, _logger);

        // Act
        var result = await service.AnalyzeResumeTextAsync("Some resume text");

        // Assert
        Assert.NotNull(result);
        Assert.Equal("Kyle Reese", result.FullName);
        Assert.Equal("kyle@resistance.org", result.ResumeEmail);
        Assert.Single(result.Skills);
    }

    [Fact]
    public async Task AnalyzeResumeTextAsync_WhenLlmFails_UsesFallbackHeuristicExtraction()
    {
        // Arrange
        var mockChat = new Mock<IChatModelService>();
        mockChat.Setup(c => c.CompleteAsync(It.IsAny<ChatRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ChatResponse.Failure("Gemini", "test", "Internal error"));

        var service = new ResumeAnalysisService(mockChat.Object, _logger);
        var resumeText = "Experienced developer contact at dev.user@domain.com with strong knowledge of C# and Docker.";

        // Act
        var result = await service.AnalyzeResumeTextAsync(resumeText);

        // Assert
        Assert.NotNull(result);
        Assert.Equal("dev.user@domain.com", result.ResumeEmail);
        Assert.Contains(result.Skills, s => s.Name == "C#");
        Assert.Contains(result.Skills, s => s.Name == "Docker");
    }
}
