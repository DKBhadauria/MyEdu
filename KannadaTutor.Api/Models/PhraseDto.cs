namespace KannadaTutor.Api.Models;

public class PhraseDto
{
    public int Id { get; set; }
    public string Category { get; set; } = string.Empty;
    public string EnglishText { get; set; } = string.Empty;
    public string HindiText { get; set; } = string.Empty;
    public string KannadaRomanized { get; set; } = string.Empty;
    public string KannadaHindiScript { get; set; } = string.Empty;
}
