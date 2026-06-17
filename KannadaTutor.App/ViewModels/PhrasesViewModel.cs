using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KannadaTutor.App.Models;
using KannadaTutor.App.Services;
using System.Collections.ObjectModel;

namespace KannadaTutor.App.ViewModels;

public partial class PhrasesViewModel : ObservableObject
{
    private readonly LocalDbService _db;
    private readonly AudioService _audio;

    [ObservableProperty] private ObservableCollection<Phrase> phrases = [];
    [ObservableProperty] private ObservableCollection<string> categories = [];
    [ObservableProperty] private string selectedCategory = string.Empty;
    [ObservableProperty] private string searchText = string.Empty;
    [ObservableProperty] private bool isLoading;

    private List<Phrase> _allPhrases = [];

    public PhrasesViewModel(LocalDbService db, AudioService audio)
    {
        _db = db;
        _audio = audio;
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        IsLoading = true;
        _allPhrases = await _db.GetPhrasesAsync();
        var cats = await _db.GetPhraseCategoriesAsync();
        Categories = new ObservableCollection<string>(new[] { "All" }.Concat(cats));
        SelectedCategory = "All";
        ApplyFilter();
        IsLoading = false;
    }

    partial void OnSelectedCategoryChanged(string value) => ApplyFilter();
    partial void OnSearchTextChanged(string value) => ApplyFilter();

    private void ApplyFilter()
    {
        var filtered = _allPhrases.AsEnumerable();

        if (SelectedCategory != "All" && !string.IsNullOrEmpty(SelectedCategory))
            filtered = filtered.Where(p => p.Category == SelectedCategory);

        if (!string.IsNullOrWhiteSpace(SearchText))
            filtered = filtered.Where(p =>
                p.EnglishText.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ||
                p.HindiText.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ||
                p.KannadaRomanized.Contains(SearchText, StringComparison.OrdinalIgnoreCase));

        Phrases = new ObservableCollection<Phrase>(filtered);
    }

    [RelayCommand]
    private async Task ListenAsync(Phrase phrase)
    {
        try
        {
            await _audio.PlayKannadaAsync(phrase.KannadaRomanized);
        }
        catch { }
    }

    [RelayCommand]
    private async Task ToggleFavoriteAsync(Phrase phrase)
    {
        await _db.TogglePhraseFavoriteAsync(phrase.Id);
        phrase.IsFavorite = !phrase.IsFavorite;
        var idx = Phrases.IndexOf(phrase);
        if (idx >= 0) Phrases[idx] = phrase;
    }
}
