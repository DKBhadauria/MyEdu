using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KannadaTutor.App.Models;
using KannadaTutor.App.Services;
using System.Collections.ObjectModel;

namespace KannadaTutor.App.ViewModels;

public partial class FavoritesViewModel : ObservableObject
{
    private readonly LocalDbService _db;
    private readonly AudioService _audio;

    [ObservableProperty] private ObservableCollection<ConversationEntry> savedTranslations = [];
    [ObservableProperty] private ObservableCollection<Phrase> savedPhrases = [];
    [ObservableProperty] private bool isLoading;
    [ObservableProperty] private bool isEmpty;
    [ObservableProperty] private bool hasSavedTranslations;
    [ObservableProperty] private bool hasSavedPhrases;

    public FavoritesViewModel(LocalDbService db, AudioService audio)
    {
        _db = db;
        _audio = audio;
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        IsLoading = true;
        var entries = await _db.GetFavoritesAsync();
        var phrases = await _db.GetFavoritePhrasesAsync();
        SavedTranslations = new ObservableCollection<ConversationEntry>(entries);
        SavedPhrases = new ObservableCollection<Phrase>(phrases);
        HasSavedTranslations = SavedTranslations.Count > 0;
        HasSavedPhrases = SavedPhrases.Count > 0;
        IsEmpty = !HasSavedTranslations && !HasSavedPhrases;
        IsLoading = false;
    }

    [RelayCommand]
    private async Task RemoveTranslationAsync(ConversationEntry entry)
    {
        await _db.ToggleFavoriteAsync(entry.Id);
        SavedTranslations.Remove(entry);
        HasSavedTranslations = SavedTranslations.Count > 0;
        IsEmpty = !HasSavedTranslations && !HasSavedPhrases;
    }

    [RelayCommand]
    private async Task RemovePhraseAsync(Phrase phrase)
    {
        await _db.TogglePhraseFavoriteAsync(phrase.Id);
        SavedPhrases.Remove(phrase);
        HasSavedPhrases = SavedPhrases.Count > 0;
        IsEmpty = !HasSavedTranslations && !HasSavedPhrases;
    }

    [RelayCommand]
    private async Task ListenTranslationAsync(ConversationEntry entry)
    {
        try { await _audio.PlayKannadaAsync(entry.KannadaRomanized, entry.AudioCachePath); }
        catch { }
    }

    [RelayCommand]
    private async Task ListenPhraseAsync(Phrase phrase)
    {
        try { await _audio.PlayKannadaAsync(phrase.KannadaRomanized); }
        catch { }
    }
}
