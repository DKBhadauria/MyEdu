namespace GmailRagAssistant.Core.Configuration;

public sealed class GroqOptions
{
    public const string SectionName = "Groq";
    public string ApiKey { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = "https://api.groq.com/openai/v1";
}

public sealed class GeminiOptions
{
    public const string SectionName = "Gemini";
    public string ApiKey { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public string EmbeddingModel { get; set; } = string.Empty;

    // gemini-embedding-001 returns 3072 dims by default; we request a smaller vector to keep the
    // Azure AI Search F0 (free) index within its 50MB storage cap. Must match the search index dim.
    public int EmbeddingDimensions { get; set; } = 768;

    public string BaseUrl { get; set; } = "https://generativelanguage.googleapis.com/v1beta";
}

public sealed class OpenRouterOptions
{
    public const string SectionName = "OpenRouter";
    public string ApiKey { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = "https://openrouter.ai/api/v1";
}

public sealed class LlmRetryOptions
{
    public const string SectionName = "LlmRetry";
    public int MaxAttemptsPerProvider { get; set; } = 3;
    public int BaseDelayMilliseconds { get; set; } = 500;
}
