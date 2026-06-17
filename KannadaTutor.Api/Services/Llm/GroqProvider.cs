using System.Text;
using System.Text.Json;

namespace KannadaTutor.Api.Services.Llm;

public class GroqProvider : ILlmProvider
{
    private readonly HttpClient _http;
    private readonly string _apiKey;
    private const string Model = "llama-3.3-70b-versatile";

    public string Name => "Groq";

    public GroqProvider(HttpClient http, IConfiguration config)
    {
        _http = http;
        _apiKey = config["LlmProviders:Groq:ApiKey"] ?? string.Empty;
    }

    public async Task<string> CompleteAsync(string prompt, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(_apiKey))
            throw new InvalidOperationException("Groq API key not configured.");

        var body = new
        {
            model = Model,
            messages = new[] { new { role = "user", content = prompt } },
            temperature = 0.0,
            max_tokens = 512
        };

        var request = new HttpRequestMessage(HttpMethod.Post, "https://api.groq.com/openai/v1/chat/completions")
        {
            Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")
        };
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _apiKey);

        var response = await _http.SendAsync(request, ct);

        if (response.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
            throw new RateLimitException(Name);

        response.EnsureSuccessStatusCode();

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        return doc.RootElement
            .GetProperty("choices")[0]
            .GetProperty("message")
            .GetProperty("content")
            .GetString() ?? string.Empty;
    }
}
