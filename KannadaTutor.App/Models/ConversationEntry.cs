using System.ComponentModel.DataAnnotations;

namespace KannadaTutor.App.Models;

public class ConversationEntry
{
    [Key]
    public int Id { get; set; }
    public string InputText { get; set; } = string.Empty;
    public InputLanguage Language { get; set; }
    public string KannadaRomanized { get; set; } = string.Empty;
    public string KannadaHindiScript { get; set; } = string.Empty;
    public string MeaningHindi { get; set; } = string.Empty;
    public string MeaningEnglish { get; set; } = string.Empty;
    public bool IsFavorite { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string? AudioCachePath { get; set; }
}

public enum InputLanguage
{
    English,
    Hindi,
    Kannada
}
