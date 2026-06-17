namespace KannadaTutor.Api.Models;

public class TranslationRequest
{
    public string Text { get; set; } = string.Empty;
    public InputLanguage Language { get; set; } = InputLanguage.English;
}

public class ReverseTranslationRequest
{
    public string KannadaRomanized { get; set; } = string.Empty;
}

public class DeriveHindiRequest
{
    public string RomanKannada { get; set; } = string.Empty;
}

public enum InputLanguage
{
    English,
    Hindi,
    Kannada
}
