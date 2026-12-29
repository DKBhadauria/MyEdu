using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace KannadaTutor.App.Services;

public class ApiService
{
    private readonly HttpClient _http;
    private string _baseUrl;

    public ApiService()
    {
        _http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        _baseUrl = Preferences.Get("ApiBaseUrl", "https://dkumardear-kannada-tutor-api.hf.space");
    }

    public void UpdateBaseUrl(string url)
    {
        _baseUrl = url.TrimEnd('/');
        Preferences.Set("ApiBaseUrl", _baseUrl);
    }

    public string GetBaseUrl() => _baseUrl;

    public async Task<TranslationResult?> TranslateAsync(string text, string language)
    {
        var body = new { text, language = language == "Hindi" ? 1 : 0 };
        var response = await _http.PostAsJsonAsync($"{_baseUrl}/api/translate", body);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<TranslationResult>(
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
    }

    public async Task<ReverseResult?> ReverseTranslateAsync(string kannadaRomanized)
    {
        var body = new { kannadaRomanized };
        var response = await _http.PostAsJsonAsync($"{_baseUrl}/api/translate/reverse", body);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<ReverseResult>(
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
    }

    public async Task<string?> DeriveHindiScriptAsync(string romanKannada)
    {
        var body = new { romanKannada };
        var response = await _http.PostAsJsonAsync($"{_baseUrl}/api/translate/derive-hindi", body);
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<DeriveHindiResult>(
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        return result?.KannadaHindiScript;
    }

    public async Task<byte[]?> GetTtsAudioAsync(string kannadaText)
    {
        var body = new { kannadaText };
        var response = await _http.PostAsJsonAsync($"{_baseUrl}/api/tts", body);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsByteArrayAsync();
    }
}

public class TranslationResult
{
    public string KannadaRomanized { get; set; } = string.Empty;
    public string KannadaHindiScript { get; set; } = string.Empty;
    public string LiteralMeaning { get; set; } = string.Empty;
    public string ProviderUsed { get; set; } = string.Empty;
}

public class ReverseResult
{
    public string MeaningHindi { get; set; } = string.Empty;
    public string MeaningEnglish { get; set; } = string.Empty;
    public string ProviderUsed { get; set; } = string.Empty;
}

public class DeriveHindiResult
{
    public string KannadaHindiScript { get; set; } = string.Empty;
}
