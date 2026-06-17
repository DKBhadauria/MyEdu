using System.Text;
using System.Text.Json;

namespace KannadaTutor.Api.Services.Llm;

public class GeminiProvider : ILlmProvider
{
    private readonly HttpClient _http;
    private readonly string _apiKey;
    private const string Model = "gemini-2.0-flash";

    public string Name => "Gemini";

    public GeminiProvider(HttpClient http, IConfiguration config)
    {
        _http = http;
        _apiKey = config["LlmProviders:Gemini:ApiKey"] ?? string.Empty;
    }

    public async Task<string> CompleteAsync(string prompt, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(_apiKey))
            throw new InvalidOperationException("Gemini API key not configured.");

        var url = $"https://generativelanguage.googleapis.com/v1beta/models/{Model}:generateContent?key={_apiKey}";
        var body = new
        {
            contents = new[] { new { parts = new[] { new { text = prompt } } } },
            generationConfig = new { temperature = 0.0, maxOutputTokens = 512 }
        };

        var response = await _http.PostAsync(url,
            new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"), ct);

        if (response.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
            throw new RateLimitException(Name);

        response.EnsureSuccessStatusCode();

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        return doc.RootElement
            .GetProperty("candidates")[0]
            .GetProperty("content")
            .GetProperty("parts")[0]
            .GetProperty("text")
            .GetString() ?? string.Empty;
    }
}
