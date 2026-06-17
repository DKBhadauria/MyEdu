using System.Text;
using System.Text.Json;

namespace KannadaTutor.Api.Services;

public class TtsService
{
    private readonly HttpClient _http;
    private readonly IConfiguration _config;
    private readonly ILogger<TtsService> _logger;

    public TtsService(HttpClient http, IConfiguration config, ILogger<TtsService> logger)
    {
        _http = http;
        _config = config;
        _logger = logger;
    }

    public async Task<byte[]> SynthesizeAsync(string kannadaText, CancellationToken ct = default)
    {
        var apiKey = _config["GoogleCloud:TtsApiKey"];
        if (string.IsNullOrEmpty(apiKey))
            throw new InvalidOperationException("Google Cloud TTS API key not configured.");

        var body = new
        {
            input = new { text = kannadaText },
            voice = new { languageCode = "kn-IN", name = "kn-IN-Standard-A", ssmlGender = "FEMALE" },
            audioConfig = new { audioEncoding = "MP3", speakingRate = 0.9 }
        };

        var url = $"https://texttospeech.googleapis.com/v1/text:synthesize?key={apiKey}";
        var response = await _http.PostAsync(url,
            new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"), ct);

        response.EnsureSuccessStatusCode();

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        var base64 = doc.RootElement.GetProperty("audioContent").GetString() ?? string.Empty;
        return Convert.FromBase64String(base64);
    }
}
