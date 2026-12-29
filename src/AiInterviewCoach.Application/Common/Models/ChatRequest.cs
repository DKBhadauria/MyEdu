namespace AiInterviewCoach.Application.Common.Models;

/// <summary>
/// Represents a structured request to an LLM.
/// Provider-agnostic — works with Gemini, Groq, and Mistral.
/// </summary>
public sealed record ChatRequest(
    string SystemPrompt,
    IReadOnlyList<ChatMessage> Messages,
    double Temperature = 0.7,
    int MaxTokens = 2048,
    string? RequestId = null);

/// <summary>A single message in the chat conversation.</summary>
public sealed record ChatMessage(
    ChatRole Role,
    string Content);

/// <summary>Chat message roles.</summary>
public enum ChatRole
{
    System,
    User,
    Assistant
}
