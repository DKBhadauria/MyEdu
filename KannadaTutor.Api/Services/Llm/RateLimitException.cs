namespace KannadaTutor.Api.Services.Llm;

public class RateLimitException : Exception
{
    public string ProviderName { get; }

    public RateLimitException(string providerName)
        : base($"Rate limit reached for provider: {providerName}")
    {
        ProviderName = providerName;
    }
}

public class AllProvidersUnavailableException : Exception
{
    public AllProvidersUnavailableException()
        : base("All LLM providers are currently unavailable or rate-limited. Please try again later.") { }
}
