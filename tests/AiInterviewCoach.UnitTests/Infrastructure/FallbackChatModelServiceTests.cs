using AiInterviewCoach.Application.Common.Interfaces;
using AiInterviewCoach.Application.Common.Models;
using AiInterviewCoach.Infrastructure.Llm;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace AiInterviewCoach.UnitTests.Infrastructure;

public class FallbackChatModelServiceTests
{
    private readonly NullLogger<FallbackChatModelService> _logger = NullLogger<FallbackChatModelService>.Instance;

    [Fact]
    public async Task CompleteAsync_WhenFirstProviderSucceeds_ReturnsFirstProviderResponse()
    {
        // Arrange
        var p1 = new Mock<IChatModelService>();
        p1.Setup(p => p.ProviderName).Returns("Gemini");
        p1.Setup(p => p.CompleteAsync(It.IsAny<ChatRequest>(), It.IsAny<CancellationToken>()))
          .ReturnsAsync(new ChatResponse("Hello from Gemini", "Gemini", "gemini-1.5-flash", 10, 10, true));

        var p2 = new Mock<IChatModelService>();
        p2.Setup(p => p.ProviderName).Returns("Groq");

        var fallbackService = new FallbackChatModelService(new[] { p1.Object, p2.Object }, _logger);
        var request = new ChatRequest("System", new[] { new ChatMessage(ChatRole.User, "Hi") });

        // Act
        var response = await fallbackService.CompleteAsync(request);

        // Assert
        Assert.True(response.Success);
        Assert.Equal("Gemini", response.ProviderName);
        Assert.Equal("Hello from Gemini", response.Content);
        p2.Verify(p => p.CompleteAsync(It.IsAny<ChatRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CompleteAsync_WhenFirstProviderFails_ShiftsToSecondProvider()
    {
        // Arrange
        var p1 = new Mock<IChatModelService>();
        p1.Setup(p => p.ProviderName).Returns("Gemini");
        p1.Setup(p => p.CompleteAsync(It.IsAny<ChatRequest>(), It.IsAny<CancellationToken>()))
          .ReturnsAsync(ChatResponse.Failure("Gemini", "gemini-1.5-flash", "Rate limit exceeded (429)"));

        var p2 = new Mock<IChatModelService>();
        p2.Setup(p => p.ProviderName).Returns("Groq");
        p2.Setup(p => p.CompleteAsync(It.IsAny<ChatRequest>(), It.IsAny<CancellationToken>()))
          .ReturnsAsync(new ChatResponse("Hello from Groq", "Groq", "llama-3.3-70b-versatile", 15, 15, true));

        var fallbackService = new FallbackChatModelService(new[] { p1.Object, p2.Object }, _logger);
        var request = new ChatRequest("System", new[] { new ChatMessage(ChatRole.User, "Hi") });

        // Act
        var response = await fallbackService.CompleteAsync(request);

        // Assert
        Assert.True(response.Success);
        Assert.Equal("Groq", response.ProviderName);
        Assert.Equal("Hello from Groq", response.Content);
        p1.Verify(p => p.CompleteAsync(It.IsAny<ChatRequest>(), It.IsAny<CancellationToken>()), Times.Once);
        p2.Verify(p => p.CompleteAsync(It.IsAny<ChatRequest>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CompleteAsync_WhenFirstThrowsException_ShiftsToSecondProvider()
    {
        // Arrange
        var p1 = new Mock<IChatModelService>();
        p1.Setup(p => p.ProviderName).Returns("Gemini");
        p1.Setup(p => p.CompleteAsync(It.IsAny<ChatRequest>(), It.IsAny<CancellationToken>()))
          .ThrowsAsync(new HttpRequestException("Connection timed out"));

        var p2 = new Mock<IChatModelService>();
        p2.Setup(p => p.ProviderName).Returns("Mistral");
        p2.Setup(p => p.CompleteAsync(It.IsAny<ChatRequest>(), It.IsAny<CancellationToken>()))
          .ReturnsAsync(new ChatResponse("Hello from Mistral", "Mistral", "mistral-small-latest", 10, 10, true));

        var fallbackService = new FallbackChatModelService(new[] { p1.Object, p2.Object }, _logger);
        var request = new ChatRequest("System", new[] { new ChatMessage(ChatRole.User, "Hi") });

        // Act
        var response = await fallbackService.CompleteAsync(request);

        // Assert
        Assert.True(response.Success);
        Assert.Equal("Mistral", response.ProviderName);
        Assert.Equal("Hello from Mistral", response.Content);
    }

    [Fact]
    public async Task CompleteAsync_WhenAllProvidersFail_ReturnsCombinedFailureResponse()
    {
        // Arrange
        var p1 = new Mock<IChatModelService>();
        p1.Setup(p => p.ProviderName).Returns("Gemini");
        p1.Setup(p => p.CompleteAsync(It.IsAny<ChatRequest>(), It.IsAny<CancellationToken>()))
          .ReturnsAsync(ChatResponse.Failure("Gemini", "m1", "Gemini error"));

        var p2 = new Mock<IChatModelService>();
        p2.Setup(p => p.ProviderName).Returns("Groq");
        p2.Setup(p => p.CompleteAsync(It.IsAny<ChatRequest>(), It.IsAny<CancellationToken>()))
          .ReturnsAsync(ChatResponse.Failure("Groq", "m2", "Groq error"));

        var p3 = new Mock<IChatModelService>();
        p3.Setup(p => p.ProviderName).Returns("Mistral");
        p3.Setup(p => p.CompleteAsync(It.IsAny<ChatRequest>(), It.IsAny<CancellationToken>()))
          .ReturnsAsync(ChatResponse.Failure("Mistral", "m3", "Mistral error"));

        var fallbackService = new FallbackChatModelService(new[] { p1.Object, p2.Object, p3.Object }, _logger);
        var request = new ChatRequest("System", new[] { new ChatMessage(ChatRole.User, "Hi") });

        // Act
        var response = await fallbackService.CompleteAsync(request);

        // Assert
        Assert.False(response.Success);
        Assert.True(response.HasError);
        Assert.Contains("Gemini: Gemini error", response.ErrorMessage);
        Assert.Contains("Groq: Groq error", response.ErrorMessage);
        Assert.Contains("Mistral: Mistral error", response.ErrorMessage);
    }
}
