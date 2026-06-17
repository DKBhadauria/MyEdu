using System.Text;
using System.Text.Json;

namespace KannadaTutor.Api.Services.Llm;

public class CohereProvider : ILlmProvider
{
    private readonly HttpClient _http;
    private readonly string _apiKey;

    public string Name => "Cohere";

    public CohereProvider(HttpClient http, IConfiguration config)
    {
        _http = http;
        _apiKey = config["LlmProviders:Cohere:ApiKey"] ?? string.Empty;
    }

    public async Task<string> CompleteAsync(string prompt, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(_apiKey))
            throw new InvalidOperationException("Cohere API key not configured.");

        var body = new
        {
            model = "command-r",
            message = prompt,
            temperature = 0.2,
            max_tokens = 512
        };

        var request = new HttpRequestMessage(HttpMethod.Post, "https://api.cohere.com/v1/chat")
        {
            Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")
        };
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _apiKey);
        request.Headers.Add("X-Client-Name", "KannadaTutor");

        var response = await _http.SendAsync(request, ct);

        if (response.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
            throw new RateLimitException(Name);

        response.EnsureSuccessStatusCode();

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        return doc.RootElement.GetProperty("text").GetString() ?? string.Empty;
    }
}
