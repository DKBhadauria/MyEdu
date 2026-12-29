using System.Text.Json;
using DevAssistant.Application.Abstractions;
using DevAssistant.Application.Models;
using DevAssistant.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace DevAssistant.Infrastructure.Services;

public class OllamaHealthCheckService : IOllamaHealthCheckService
{
    private readonly HttpClient _httpClient;
    private readonly OllamaOptions _options;

    public OllamaHealthCheckService(
        HttpClient httpClient,
        IOptions<OllamaOptions> options)
    {
        _httpClient = httpClient;
        _options = options.Value;
    }

    public async Task<OllamaHealthResult> CheckAsync(
        CancellationToken cancellationToken = default)
    {
        var result = new OllamaHealthResult
        {
            ConfiguredModel = _options.Model
        };

        try
        {
            using var response = await _httpClient.GetAsync(
                "api/tags",
                cancellationToken);

            response.EnsureSuccessStatusCode();

            using var document = await JsonDocument.ParseAsync(
                await response.Content.ReadAsStreamAsync(cancellationToken),
                cancellationToken: cancellationToken);

            result.IsReachable = true;

            if (document.RootElement.TryGetProperty("models", out var models))
            {
                result.ModelAvailable = models
                    .EnumerateArray()
                    .Any(model =>
                        model.TryGetProperty("name", out var name) &&
                        string.Equals(
                            name.GetString(),
                            _options.Model,
                            StringComparison.OrdinalIgnoreCase));
            }

            result.Status = result.ModelAvailable
                ? "Connected"
                : "ModelNotFound";

            if (!result.ModelAvailable)
            {
                result.Error = "Ollama is reachable, but the configured model was not found.";
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            result.Status = "Unavailable";
            result.Error = "Ollama request timed out.";
        }
        catch (HttpRequestException)
        {
            result.Status = "Unavailable";
            result.Error = "Could not connect to the Ollama server.";
        }
        catch (JsonException)
        {
            result.IsReachable = true;
            result.Status = "InvalidResponse";
            result.Error = "Ollama returned an invalid response.";
        }

        return result;
    }
}