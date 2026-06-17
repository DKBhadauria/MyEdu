using System.ComponentModel.DataAnnotations;

namespace KannadaTutor.App.Models;

public class Phrase
{
    [Key]
    public int Id { get; set; }
    public string Category { get; set; } = string.Empty;
    public string EnglishText { get; set; } = string.Empty;
    public string HindiText { get; set; } = string.Empty;
    public string KannadaRomanized { get; set; } = string.Empty;
    public string KannadaHindiScript { get; set; } = string.Empty;
    public bool IsFavorite { get; set; }
}
