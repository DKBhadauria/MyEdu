using System.Text.Json;
using KannadaTutor.Api.Models;
using KannadaTutor.Api.Services.Llm;

namespace KannadaTutor.Api.Services;

public class TranslationService
{
    private readonly LlmOrchestrator _orchestrator;
    private readonly ILogger<TranslationService> _logger;

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public TranslationService(LlmOrchestrator orchestrator, ILogger<TranslationService> logger)
    {
        _orchestrator = orchestrator;
        _logger = logger;
    }

    public async Task<TranslationResponse> TranslateToKannadaAsync(TranslationRequest request, CancellationToken ct = default)
    {
        var langLabel = request.Language == InputLanguage.Hindi ? "Hindi" : "English";
        var prompt = $$"""
            You are an expert Kannada language teacher. Translate this {{langLabel}} phrase into standard spoken Kannada (Bangalore dialect, most commonly used form).

            STRICT RULES — follow exactly:
            1. kannadaRomanized: Phonetic English spelling of the Kannada. Use simple letters (a, aa, i, ee, u, oo, e, o). Example: "Namaskara, heegiddira?"
            2. kannadaHindiScript: The SAME Kannada pronunciation written in Devanagari (Hindi letters) — NOT a Hindi translation. Example: "नमस्कार, हेगिद्दिर?"
            3. literalMeaning: Word-for-word English gloss of what the Kannada means.
            4. NEVER use actual Kannada script (ಅ ಆ ಇ etc.) anywhere.
            5. Give ONE answer only — the single most natural, common way to say it.

            Return ONLY this JSON (no markdown, no extra text):
            {"kannadaRomanized":"...","kannadaHindiScript":"...","literalMeaning":"..."}

            {{langLabel}} input: {{request.Text}}
            """;

        var (raw, provider) = await _orchestrator.CompleteAsync(prompt, ct);
        var cleaned = ExtractJson(raw);

        try
        {
            var result = JsonSerializer.Deserialize<TranslationResponse>(cleaned, JsonOpts)
                ?? new TranslationResponse();
            result.ProviderUsed = provider;
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to parse translation JSON from {Provider}. Raw: {Raw}", provider, raw);
            return new TranslationResponse
            {
                KannadaRomanized = raw,
                KannadaHindiScript = raw,
                LiteralMeaning = request.Text,
                ProviderUsed = provider
            };
        }
    }

    public async Task<ReverseTranslationResponse> TranslateFromKannadaAsync(ReverseTranslationRequest request, CancellationToken ct = default)
    {
        var prompt = $$"""
            You are a Kannada language expert. The following is a Kannada phrase written in Roman (English) script.
            Provide its meaning in both Hindi and English.

            Return ONLY valid JSON with no markdown, no code blocks, no explanation:
            {
              "meaningHindi": "...",
              "meaningEnglish": "..."
            }

            Kannada phrase (Roman): {{request.KannadaRomanized}}
            """;

        var (raw, provider) = await _orchestrator.CompleteAsync(prompt, ct);
        var cleaned = ExtractJson(raw);

        try
        {
            var result = JsonSerializer.Deserialize<ReverseTranslationResponse>(cleaned, JsonOpts)
                ?? new ReverseTranslationResponse();
            result.ProviderUsed = provider;
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to parse reverse translation JSON. Raw: {Raw}", raw);
            return new ReverseTranslationResponse
            {
                MeaningEnglish = raw,
                MeaningHindi = raw,
                ProviderUsed = provider
            };
        }
    }

    // Converts Roman-script Kannada to Devanagari phonetically (used when user corrects a translation)
    public async Task<string> DeriveHindiScriptAsync(string romanKannada, CancellationToken ct = default)
    {
        var prompt = $$"""
            You are a Kannada transliteration expert.
            The text below is Kannada written phonetically in English/Roman letters.
            Write the SAME Kannada sounds using Devanagari (Hindi) letters — this is phonetic transcription, NOT a Hindi translation.

            Rules:
            - Map each Kannada sound to the closest Devanagari letter
            - Do NOT translate to Hindi; just write how the Kannada sounds using Hindi script
            - Return ONLY the Devanagari text, no explanation, no extra text

            Kannada (Roman): {{romanKannada}}
            """;

        var (raw, _) = await _orchestrator.CompleteAsync(prompt, ct);
        return raw.Trim();
    }

    private static string ExtractJson(string raw)
    {
        var start = raw.IndexOf('{');
        var end = raw.LastIndexOf('}');
        if (start >= 0 && end > start)
            return raw[start..(end + 1)];
        return raw;
    }
}
