using System.Text.Json;
using System.Text.RegularExpressions;
using AiInterviewCoach.Application.Common.Interfaces;
using AiInterviewCoach.Application.Common.Models;

namespace AiInterviewCoach.Infrastructure.Llm;

public class MockChatModelService : IChatModelService
{
    public string ProviderName => "MockAI";
    public string ModelName => "mock-model-v1";

    public Task<ChatResponse> CompleteAsync(
        ChatRequest request,
        CancellationToken cancellationToken = default)
    {
        // Extract email and skills from prompt if present, or return realistic default
        var combinedText = string.Join(" ", request.Messages.Select(m => m.Content));

        var emailMatch = Regex.Match(combinedText, @"[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}");
        var email = emailMatch.Success ? emailMatch.Value : "candidate.resume@example.com";

        var skills = new List<object>
        {
            new { Name = "C#", Years = 5, Level = "Advanced" },
            new { Name = ".NET Core", Years = 5, Level = "Advanced" },
            new { Name = "ASP.NET Core Minimal APIs", Years = 3, Level = "Advanced" },
            new { Name = "SQL", Years = 4, Level = "Intermediate" },
            new { Name = "Docker", Years = 2, Level = "Intermediate" }
        };

        var extractedData = new
        {
            FullName = "Alex Developer",
            ResumeEmail = email,
            TotalExperienceYears = 5,
            Summary = "Senior Software Engineer specializing in backend architectures, microservices, and clean distributed systems.",
            Skills = skills
        };

        var json = JsonSerializer.Serialize(extractedData);
        return Task.FromResult(new ChatResponse(json, ProviderName, ModelName, 100, 100, true));
    }
}
