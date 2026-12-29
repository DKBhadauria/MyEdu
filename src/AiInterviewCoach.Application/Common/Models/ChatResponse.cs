namespace AiInterviewCoach.Application.Common.Models;

/// <summary>
/// Represents the response from an LLM.
/// Includes the content, usage metadata, and provider information.
/// </summary>
public sealed record ChatResponse(
    string Content,
    string ProviderName,
    string Model,
    int InputTokens,
    int OutputTokens,
    bool Success,
    string? ErrorMessage = null)
{
    /// <summary>Total tokens consumed (input + output).</summary>
    public int TotalTokens => InputTokens + OutputTokens;

    /// <summary>Whether the response contains an error.</summary>
    public bool HasError => !Success || !string.IsNullOrEmpty(ErrorMessage);

    /// <summary>Creates a failure response for a given provider.</summary>
    public static ChatResponse Failure(string providerName, string model, string errorMessage) =>
        new(string.Empty, providerName, model, 0, 0, false, errorMessage);
}
