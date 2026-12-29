using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using AiInterviewCoach.Application.Common.Interfaces;
using AiInterviewCoach.Application.Common.Models;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace AiInterviewCoach.Infrastructure.Llm;

public class GeminiChatModelService : IChatModelService
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<GeminiChatModelService> _logger;
    private readonly string _apiKey;
    private readonly string _model;

    public string ProviderName => "Gemini";
    public string ModelName => _model;

    public GeminiChatModelService(
        HttpClient httpClient,
        IConfiguration configuration,
        ILogger<GeminiChatModelService> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
        _apiKey = configuration["Llm:Gemini:ApiKey"] ?? string.Empty;
        _model = configuration["Llm:Gemini:Model"] ?? "gemini-1.5-flash";
    }

    public async Task<ChatResponse> CompleteAsync(
        ChatRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_apiKey))
        {
            return ChatResponse.Failure(ProviderName, ModelName, "Gemini API key is not configured.");
        }

        try
        {
            var url = $"https://generativelanguage.googleapis.com/v1beta/models/{_model}:generateContent?key={_apiKey}";

            var contents = new List<object>();

            // System instruction if present
            if (!string.IsNullOrWhiteSpace(request.SystemPrompt))
            {
                contents.Add(new
                {
                    role = "user",
                    parts = new[] { new { text = $"System Instructions: {request.SystemPrompt}" } }
                });
            }

            foreach (var msg in request.Messages)
            {
                contents.Add(new
                {
                    role = msg.Role == ChatRole.Assistant ? "model" : "user",
                    parts = new[] { new { text = msg.Content } }
                });
            }

            var payload = new
            {
                contents,
                generationConfig = new
                {
                    temperature = request.Temperature,
                    maxOutputTokens = request.MaxTokens
                }
            };

            var httpResponse = await _httpClient.PostAsJsonAsync(url, payload, cancellationToken);

            if (!httpResponse.IsSuccessStatusCode)
            {
                var errorBody = await httpResponse.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogWarning("Gemini API returned status code {StatusCode}: {ErrorBody}", httpResponse.StatusCode, errorBody);
                return ChatResponse.Failure(ProviderName, ModelName, $"Gemini API error ({httpResponse.StatusCode}): {errorBody}");
            }

            using var doc = await JsonDocument.ParseAsync(await httpResponse.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
            var root = doc.RootElement;

            if (root.TryGetProperty("candidates", out var candidates) && candidates.GetArrayLength() > 0)
            {
                var candidate = candidates[0];
                if (candidate.TryGetProperty("content", out var content) &&
                    content.TryGetProperty("parts", out var parts) &&
                    parts.GetArrayLength() > 0)
                {
                    var text = parts[0].GetProperty("text").GetString() ?? string.Empty;
                    return new ChatResponse(text, ProviderName, ModelName, 0, 0, true);
                }
            }

            return ChatResponse.Failure(ProviderName, ModelName, "Gemini returned empty or unexpected response format.");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Gemini provider exception: {Message}", ex.Message);
            return ChatResponse.Failure(ProviderName, ModelName, ex.Message);
        }
    }
}
