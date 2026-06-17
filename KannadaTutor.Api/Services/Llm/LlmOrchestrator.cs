using Microsoft.Extensions.Caching.Memory;

namespace KannadaTutor.Api.Services.Llm;

public class LlmOrchestrator
{
    private readonly IReadOnlyList<ILlmProvider> _providers;
    private readonly IMemoryCache _cache;
    private readonly ILogger<LlmOrchestrator> _logger;

    private const string CacheKeyPrefix = "llm_unavailable_";
    private const int MaxRetries = 3;                           // retries per provider
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(1); // base delay between retries
    private static readonly TimeSpan CooldownBase = TimeSpan.FromSeconds(30); // base rate-limit cooldown

    public LlmOrchestrator(IEnumerable<ILlmProvider> providers, IMemoryCache cache, ILogger<LlmOrchestrator> logger)
    {
        _providers = providers.ToList();
        _cache = cache;
        _logger = logger;
    }

    public async Task<(string Result, string ProviderUsed)> CompleteAsync(string prompt, CancellationToken ct = default)
    {
        // Gemini is first in the list — always tried first
        foreach (var provider in _providers)
        {
            if (_cache.TryGetValue(CacheKeyPrefix + provider.Name, out _))
            {
                _logger.LogDebug("Skipping {Provider} — in rate-limit cooldown", provider.Name);
                continue;
            }

            for (int attempt = 1; attempt <= MaxRetries; attempt++)
            {
                try
                {
                    _logger.LogDebug("Provider {Provider} — attempt {Attempt}/{Max}", provider.Name, attempt, MaxRetries);
                    var result = await provider.CompleteAsync(prompt, ct);
                    _logger.LogInformation("Success: {Provider} on attempt {Attempt}", provider.Name, attempt);
                    return (result, provider.Name);
                }
                catch (RateLimitException ex)
                {
                    // Rate limit is not retryable — cool this provider down and move on immediately
                    var cooldownAttempts = GetCooldownAttemptCount(provider.Name);
                    var cooldown = CooldownBase * Math.Pow(2, cooldownAttempts);
                    _logger.LogWarning("Rate limit on {Provider}. Cooldown: {Cooldown}s. Switching to next provider.",
                        ex.ProviderName, cooldown.TotalSeconds);
                    _cache.Set(CacheKeyPrefix + provider.Name, true, cooldown);
                    IncrementCooldownAttemptCount(provider.Name);
                    goto NextProvider; // skip remaining retries for this provider
                }
                catch (OperationCanceledException)
                {
                    throw; // don't retry cancellations
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Provider {Provider} failed on attempt {Attempt}/{Max}: {Message}",
                        provider.Name, attempt, MaxRetries, ex.Message);

                    if (attempt < MaxRetries)
                    {
                        // Exponential back-off: 1s, 2s before attempts 2 and 3
                        var delay = RetryDelay * Math.Pow(2, attempt - 1);
                        _logger.LogDebug("Retrying {Provider} in {Delay}ms...", provider.Name, delay.TotalMilliseconds);
                        await Task.Delay(delay, ct);
                    }
                    // On last retry failure fall through to NextProvider
                }
            }

            _logger.LogError("Provider {Provider} exhausted all {Max} retries. Switching to next provider.", provider.Name, MaxRetries);

            NextProvider:;
        }

        throw new AllProvidersUnavailableException();
    }

    private int GetCooldownAttemptCount(string providerName)
    {
        _cache.TryGetValue($"llm_cooldown_attempts_{providerName}", out int count);
        return count;
    }

    private void IncrementCooldownAttemptCount(string providerName)
    {
        var key = $"llm_cooldown_attempts_{providerName}";
        _cache.TryGetValue(key, out int count);
        _cache.Set(key, count + 1, TimeSpan.FromHours(1));
    }
}
