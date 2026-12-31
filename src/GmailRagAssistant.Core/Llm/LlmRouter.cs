using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Polly;
using Polly.Retry;
using GmailRagAssistant.Core.Configuration;

namespace GmailRagAssistant.Core.Llm;

/// <summary>
/// Cascades chat completions across providers in priority order (Groq -> Gemini -> OpenRouter),
/// retrying each provider a few times before failing over to the next. Embeddings always go to
/// Gemini since it's the only provider in the chain with a free embeddings endpoint.
/// </summary>
public sealed class LlmRouter : ILlmRouter
{
    private readonly IReadOnlyList<ILlmClient> _completionProviders;
    private readonly IEmbeddingClient _embeddingClient;
    private readonly ResiliencePipeline _retryPipeline;
    private readonly ILogger<LlmRouter> _logger;

    public LlmRouter(
        GroqClient groqClient,
        GeminiClient geminiClient,
        OpenRouterClient openRouterClient,
        IOptions<LlmRetryOptions> retryOptions,
        ILogger<LlmRouter> logger)
    {
        _completionProviders = [groqClient, geminiClient, openRouterClient];
        _embeddingClient = geminiClient;
        _logger = logger;

        var retry = retryOptions.Value;
        _retryPipeline = new ResiliencePipelineBuilder()
            .AddRetry(new RetryStrategyOptions
            {
                MaxRetryAttempts = Math.Max(0, retry.MaxAttemptsPerProvider - 1),
                Delay = TimeSpan.FromMilliseconds(retry.BaseDelayMilliseconds),
                BackoffType = DelayBackoffType.Exponential,
                ShouldHandle = new PredicateBuilder().Handle<Exception>()
            })
            .Build();
    }

    public async Task<string> CompleteAsync(string promptText, CancellationToken cancellationToken = default)
    {
        List<Exception>? failures = null;

        foreach (var provider in _completionProviders)
        {
            try
            {
                return await _retryPipeline.ExecuteAsync(
                    async ct => await provider.CompleteAsync(promptText, ct),
                    cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "LLM provider {Provider} exhausted retries; falling back to next provider.", provider.ProviderName);
                (failures ??= []).Add(ex);
            }
        }

        throw new AggregateException("All LLM providers failed after retries.", failures ?? []);
    }

    public Task<float[]> EmbedAsync(string text, CancellationToken cancellationToken = default)
        => _retryPipeline.ExecuteAsync(
            async ct => await _embeddingClient.EmbedAsync(text, ct),
            cancellationToken).AsTask();
}
