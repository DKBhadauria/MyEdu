using System.Net.Http.Json;
using Microsoft.Extensions.Options;
using GmailRagAssistant.Core.Configuration;

namespace GmailRagAssistant.Core.Llm;

public sealed class GroqClient : ILlmClient
{
    private readonly HttpClient _httpClient;
    private readonly GroqOptions _options;

    public string ProviderName => "Groq";

    public GroqClient(HttpClient httpClient, IOptions<GroqOptions> options)
    {
        _httpClient = httpClient;
        _options = options.Value;
    }

    public async Task<string> CompleteAsync(string promptText, CancellationToken cancellationToken = default)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"{_options.BaseUrl}/chat/completions");
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _options.ApiKey);
        request.Content = JsonContent.Create(new OpenAiChatRequest
        {
            Model = _options.Model,
            Messages = [new OpenAiChatMessage { Role = "user", Content = promptText }]
        });

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        var payload = await response.Content.ReadFromJsonAsync<OpenAiChatResponse>(cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Groq returned an empty response.");

        return payload.Choices.FirstOrDefault()?.Message.Content
            ?? throw new InvalidOperationException("Groq response contained no choices.");
    }
}
