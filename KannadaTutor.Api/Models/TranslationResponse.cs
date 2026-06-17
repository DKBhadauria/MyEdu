namespace KannadaTutor.Api.Models;

public class TranslationResponse
{
    public string KannadaRomanized { get; set; } = string.Empty;
    public string KannadaHindiScript { get; set; } = string.Empty;
    public string LiteralMeaning { get; set; } = string.Empty;
    public string ProviderUsed { get; set; } = string.Empty;
}

public class ReverseTranslationResponse
{
    public string MeaningHindi { get; set; } = string.Empty;
    public string MeaningEnglish { get; set; } = string.Empty;
    public string ProviderUsed { get; set; } = string.Empty;
}

public class TtsRequest
{
    public string KannadaText { get; set; } = string.Empty;
}
