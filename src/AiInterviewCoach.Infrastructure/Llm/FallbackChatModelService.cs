using AiInterviewCoach.Application.Common.Interfaces;
using AiInterviewCoach.Application.Common.Models;
using Microsoft.Extensions.Logging;

namespace AiInterviewCoach.Infrastructure.Llm;

public class FallbackChatModelService : IChatModelService
{
    private readonly IReadOnlyList<IChatModelService> _providers;
    private readonly ILogger<FallbackChatModelService> _logger;

    public string ProviderName => "FallbackOrchestrator";
    public string ModelName => _providers.Count > 0 ? _providers[0].ModelName : "none";

    public FallbackChatModelService(
        IEnumerable<IChatModelService> providers,
        ILogger<FallbackChatModelService> logger)
    {
        _providers = providers.ToList();
        _logger = logger;
    }

    public async Task<ChatResponse> CompleteAsync(
        ChatRequest request,
        CancellationToken cancellationToken = default)
    {
        if (_providers.Count == 0)
        {
            return ChatResponse.Failure(ProviderName, ModelName, "No LLM providers configured in fallback loop.");
        }

        var errors = new List<string>();

        foreach (var provider in _providers)
        {
            try
            {
                _logger.LogInformation("Attempting LLM completion via provider '{Provider}' (Model: {Model})...",
                    provider.ProviderName, provider.ModelName);

                var response = await provider.CompleteAsync(request, cancellationToken);

                if (response.Success && !response.HasError && !string.IsNullOrWhiteSpace(response.Content))
                {
                    _logger.LogInformation("LLM completion succeeded via provider '{Provider}'.", provider.ProviderName);
                    return response;
                }

                var errorMsg = response.ErrorMessage ?? "Empty content returned.";
                _logger.LogWarning("Provider '{Provider}' failed: {Error}. Shifting to next provider...",
                    provider.ProviderName, errorMsg);
                errors.Add($"{provider.ProviderName}: {errorMsg}");
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Provider '{Provider}' threw an exception: {Message}. Shifting to next provider...",
                    provider.ProviderName, ex.Message);
                errors.Add($"{provider.ProviderName}: {ex.Message}");
            }
        }

        var combinedErrors = string.Join(" | ", errors);
        _logger.LogError("All LLM providers in fallback loop failed: {Errors}", combinedErrors);

        return ChatResponse.Failure(
            ProviderName,
            ModelName,
            $"All configured LLM providers in fallback loop failed: {combinedErrors}");
    }
}
