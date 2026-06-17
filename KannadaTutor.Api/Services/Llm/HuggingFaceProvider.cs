using System.Text;
using System.Text.Json;

namespace KannadaTutor.Api.Services.Llm;

public class HuggingFaceProvider : ILlmProvider
{
    private readonly HttpClient _http;
    private readonly string _apiKey;
    private const string Model = "mistralai/Mistral-7B-Instruct-v0.3";

    public string Name => "HuggingFace";

    public HuggingFaceProvider(HttpClient http, IConfiguration config)
    {
        _http = http;
        _apiKey = config["LlmProviders:HuggingFace:ApiKey"] ?? string.Empty;
    }

    public async Task<string> CompleteAsync(string prompt, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(_apiKey))
            throw new InvalidOperationException("HuggingFace API key not configured.");

        var body = new
        {
            inputs = $"<s>[INST] {prompt} [/INST]",
            parameters = new { max_new_tokens = 512, temperature = 0.2, return_full_text = false }
        };

        var request = new HttpRequestMessage(HttpMethod.Post,
            $"https://api-inference.huggingface.co/models/{Model}")
        {
            Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")
        };
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _apiKey);

        var response = await _http.SendAsync(request, ct);

        if (response.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
            throw new RateLimitException(Name);

        response.EnsureSuccessStatusCode();

        var content = await response.Content.ReadAsStringAsync(ct);
        using var doc = JsonDocument.Parse(content);
        var root = doc.RootElement;

        if (root.ValueKind == JsonValueKind.Array && root.GetArrayLength() > 0)
            return root[0].GetProperty("generated_text").GetString() ?? string.Empty;

        return root.GetProperty("generated_text").GetString() ?? string.Empty;
    }
}
