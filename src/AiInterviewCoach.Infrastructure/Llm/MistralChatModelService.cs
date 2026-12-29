using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AiInterviewCoach.Application.Common.Interfaces;
using AiInterviewCoach.Application.Common.Models;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace AiInterviewCoach.Infrastructure.Llm;

public class MistralChatModelService : IChatModelService
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<MistralChatModelService> _logger;
    private readonly string _apiKey;
    private readonly string _model;

    public string ProviderName => "Mistral";
    public string ModelName => _model;

    public MistralChatModelService(
        HttpClient httpClient,
        IConfiguration configuration,
        ILogger<MistralChatModelService> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
        _apiKey = configuration["Llm:Mistral:ApiKey"] ?? string.Empty;
        _model = configuration["Llm:Mistral:Model"] ?? "mistral-small-latest";
    }

    public async Task<ChatResponse> CompleteAsync(
        ChatRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_apiKey))
        {
            return ChatResponse.Failure(ProviderName, ModelName, "Mistral API key is not configured.");
        }

        try
        {
            var messages = new List<object>();

            if (!string.IsNullOrWhiteSpace(request.SystemPrompt))
            {
                messages.Add(new { role = "system", content = request.SystemPrompt });
            }

            foreach (var msg in request.Messages)
            {
                var role = msg.Role switch
                {
                    ChatRole.System => "system",
                    ChatRole.Assistant => "assistant",
                    _ => "user"
                };
                messages.Add(new { role, content = msg.Content });
            }

            var payload = new
            {
                model = _model,
                messages,
                temperature = request.Temperature,
                max_tokens = request.MaxTokens
            };

            using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "https://api.mistral.ai/v1/chat/completions");
            httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
            httpRequest.Content = JsonContent.Create(payload);

            var httpResponse = await _httpClient.SendAsync(httpRequest, cancellationToken);

            if (!httpResponse.IsSuccessStatusCode)
            {
                var errorBody = await httpResponse.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogWarning("Mistral API returned status code {StatusCode}: {ErrorBody}", httpResponse.StatusCode, errorBody);
                return ChatResponse.Failure(ProviderName, ModelName, $"Mistral API error ({httpResponse.StatusCode}): {errorBody}");
            }

            using var doc = await JsonDocument.ParseAsync(await httpResponse.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
            var root = doc.RootElement;

            if (root.TryGetProperty("choices", out var choices) && choices.GetArrayLength() > 0)
            {
                var message = choices[0].GetProperty("message");
                var text = message.GetProperty("content").GetString() ?? string.Empty;

                var promptTokens = 0;
                var completionTokens = 0;
                if (root.TryGetProperty("usage", out var usage))
                {
                    promptTokens = usage.TryGetProperty("prompt_tokens", out var pt) ? pt.GetInt32() : 0;
                    completionTokens = usage.TryGetProperty("completion_tokens", out var ct) ? ct.GetInt32() : 0;
                }

                return new ChatResponse(text, ProviderName, ModelName, promptTokens, completionTokens, true);
            }

            return ChatResponse.Failure(ProviderName, ModelName, "Mistral returned empty choices.");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Mistral provider exception: {Message}", ex.Message);
            return ChatResponse.Failure(ProviderName, ModelName, ex.Message);
        }
    }
}
