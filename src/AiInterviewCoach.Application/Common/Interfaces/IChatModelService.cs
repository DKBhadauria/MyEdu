using AiInterviewCoach.Application.Common.Models;

namespace AiInterviewCoach.Application.Common.Interfaces;

/// <summary>
/// Abstraction for LLM chat completions.
/// Implementations handle Gemini, Groq, and Mistral providers.
/// Business logic never depends on a specific provider.
/// </summary>
public interface IChatModelService
{
    /// <summary>The LLM provider name (e.g. "Gemini", "Groq", "Mistral").</summary>
    string ProviderName { get; }

    /// <summary>The model identifier being used.</summary>
    string ModelName { get; }

    /// <summary>
    /// Sends a chat request to the LLM and returns the response.
    /// </summary>
    /// <param name="request">The structured chat request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A <see cref="ChatResponse"/> with the model output and usage metadata.</returns>
    Task<ChatResponse> CompleteAsync(
        ChatRequest request,
        CancellationToken cancellationToken = default);
}
