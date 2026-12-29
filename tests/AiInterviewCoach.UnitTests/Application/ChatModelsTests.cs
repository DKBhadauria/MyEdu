using AiInterviewCoach.Application.Common.Models;
using FluentAssertions;
using Xunit;

namespace AiInterviewCoach.UnitTests.Application;

public class ChatModelsTests
{
    [Fact]
    public void ChatResponse_TotalTokens_ShouldSumInputAndOutputTokens()
    {
        var response = new ChatResponse("test", "MockProvider", "mock-v1", 120, 80, true);

        response.TotalTokens.Should().Be(200);
        response.HasError.Should().BeFalse();
    }

    [Fact]
    public void ChatResponse_Failure_ShouldFlagError()
    {
        var failure = ChatResponse.Failure("Gemini", "gemini-1.5-flash", "Rate limit exceeded");

        failure.Success.Should().BeFalse();
        failure.HasError.Should().BeTrue();
        failure.ErrorMessage.Should().Be("Rate limit exceeded");
        failure.TotalTokens.Should().Be(0);
    }
}
