using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KannadaTutor.App.Models;
using KannadaTutor.App.Services;
using System.Collections.ObjectModel;

namespace KannadaTutor.App.ViewModels;

public partial class HistoryViewModel : ObservableObject
{
    private readonly LocalDbService _db;
    private readonly AudioService _audio;
    private readonly ApiService _api;

    [ObservableProperty] private ObservableCollection<ConversationEntry> entries = [];
    [ObservableProperty] private bool isLoading;
    [ObservableProperty] private bool isEmpty;

    public HistoryViewModel(LocalDbService db, AudioService audio, ApiService api)
    {
        _db = db;
        _audio = audio;
        _api = api;
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        IsLoading = true;
        var data = await _db.GetConversationsAsync();
        Entries = new ObservableCollection<ConversationEntry>(data);
        IsEmpty = Entries.Count == 0;
        IsLoading = false;
    }

    [RelayCommand]
    private async Task DeleteAsync(ConversationEntry entry)
    {
        await _db.DeleteConversationAsync(entry.Id);
        Entries.Remove(entry);
        IsEmpty = Entries.Count == 0;
    }

    [RelayCommand]
    private async Task ToggleFavoriteAsync(ConversationEntry entry)
    {
        await _db.ToggleFavoriteAsync(entry.Id);
        entry.IsFavorite = !entry.IsFavorite;
        var idx = Entries.IndexOf(entry);
        if (idx >= 0)
            Entries[idx] = entry;
    }

    [RelayCommand]
    private async Task ListenAsync(ConversationEntry entry)
    {
        try
        {
            await _audio.PlayKannadaAsync(entry.KannadaRomanized, entry.AudioCachePath);
        }
        catch { }
    }

    [RelayCommand]
    private async Task EditAsync(ConversationEntry entry)
    {
        var corrected = await Application.Current!.Windows[0].Page!.DisplayPromptAsync(
            "Edit Kannada",
            "Correct the Kannada (Roman letters):",
            initialValue: entry.KannadaRomanized,
            maxLength: 200,
            keyboard: Keyboard.Text);

        if (string.IsNullOrWhiteSpace(corrected) || corrected == entry.KannadaRomanized)
            return;

        try
        {
            var hindiScript = await _api.DeriveHindiScriptAsync(corrected);
            var newHindi = hindiScript ?? entry.KannadaHindiScript;
            await _db.UpdateConversationTranslationAsync(entry.Id, corrected, newHindi);

            // Refresh the item in-place
            var idx = Entries.IndexOf(entry);
            if (idx >= 0)
            {
                entry.KannadaRomanized = corrected;
                entry.KannadaHindiScript = newHindi;
                Entries[idx] = entry;
            }
        }
        catch
        {
            await Application.Current!.Windows[0].Page!.DisplayAlert(
                "Error", "Could not update translation. Check API connection.", "OK");
        }
    }

    [RelayCommand]
    private async Task ClearAllAsync()
    {
        await _db.ClearAllConversationsAsync();
        Entries.Clear();
        IsEmpty = true;
    }
}
