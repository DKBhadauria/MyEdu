using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace KannadaTutor.App.Models;

public partial class TranslationResultItem : ObservableObject
{
    public int EntryId { get; set; }
    public string InputText { get; set; } = string.Empty;
    public string KannadaRomanized { get; set; } = string.Empty;
    public string KannadaHindiScript { get; set; } = string.Empty;
    public string MeaningHindi { get; set; } = string.Empty;
    public string MeaningEnglish { get; set; } = string.Empty;
    public string ProviderUsed { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    [ObservableProperty] private bool isFavorite;

    public bool HasHindiScript => !string.IsNullOrEmpty(KannadaHindiScript);
    public bool HasMeaning => !string.IsNullOrEmpty(MeaningHindi);

    // Self-contained commands wired by the ViewModel
    public ICommand? DeleteCommand { get; set; }
    public ICommand? ToggleFavoriteCommand { get; set; }
    public ICommand? ListenCommand { get; set; }
}
