using System.Globalization;
using System.Collections.ObjectModel;
using CommunityToolkit.Maui.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KannadaTutor.App.Models;
using KannadaTutor.App.Services;

namespace KannadaTutor.App.ViewModels;

public partial class TranslatorViewModel : ObservableObject
{
    private readonly ApiService _api;
    private readonly LocalDbService _db;
    private readonly AudioService _audio;
    private readonly ISpeechToText _stt;

    [ObservableProperty] private string inputText = string.Empty;
    [ObservableProperty] private bool isLoading;
    [ObservableProperty] private bool isListening;
    [ObservableProperty] private bool hasResults;
    [ObservableProperty] private string errorMessage = string.Empty;
    [ObservableProperty] private bool micInHindi;  // false = English mic, true = Hindi mic

    public ObservableCollection<TranslationResultItem> Results { get; } = [];

    private CancellationTokenSource? _listenCts;
    private Timer? _pauseTimer;

    public TranslatorViewModel(ApiService api, LocalDbService db, AudioService audio, ISpeechToText stt)
    {
        _api = api;
        _db = db;
        _audio = audio;
        _stt = stt;
    }

    // ── Open Settings ──────────────────────────────────────────────────────
    [RelayCommand]
    private async Task OpenSettingsAsync()
        => await Shell.Current.GoToAsync("Settings");

    // ── Toggle mic language EN ↔ HI ────────────────────────────────────────
    [RelayCommand]
    private void ToggleMicLanguage() => MicInHindi = !MicInHindi;

    // ── Auto-detect input language from character set ──────────────────────
    private static string DetectLanguage(string text)
    {
        foreach (char c in text)
        {
            if (c >= 'ऀ' && c <= 'ॿ') return "Hindi";    // Devanagari
            if (c >= 'ಀ' && c <= '೿') return "Kannada";  // Kannada script
        }
        return "English";
    }

    // ── Speech-to-Text with 6-second silence auto-translate ───────────────
    [RelayCommand]
    private async Task ToggleListenAsync()
    {
        if (IsListening)
        {
            _pauseTimer?.Change(Timeout.Infinite, Timeout.Infinite);
            _listenCts?.Cancel();
            return;
        }

        var status = await Permissions.RequestAsync<Permissions.Microphone>();
        if (status != PermissionStatus.Granted)
        {
            ErrorMessage = "Microphone permission denied. Enable it in device Settings.";
            return;
        }

        _listenCts = new CancellationTokenSource();
        IsListening = true;
        ErrorMessage = string.Empty;
        InputText = string.Empty;

        // Timer fires after 6 seconds of speech pause → cancel → auto-translate
        _pauseTimer = new Timer(_ =>
            MainThread.BeginInvokeOnMainThread(() => _listenCts?.Cancel()),
            null, Timeout.Infinite, Timeout.Infinite);

        try
        {
            // Use the locale matching the mic language toggle (EN or HI)
            var locale = MicInHindi ? "hi-IN" : "en-IN";
            var result = await _stt.ListenAsync(
                CultureInfo.GetCultureInfo(locale),
                new Progress<string>(partial =>
                {
                    InputText = partial;
                    // Reset 6-second silence timer on every new word
                    _pauseTimer?.Change(6000, Timeout.Infinite);
                }),
                _listenCts.Token);

            if (result.IsSuccessful && !string.IsNullOrWhiteSpace(result.Text))
                InputText = result.Text;
        }
        catch (OperationCanceledException) { /* timer or user stopped — fall through */ }
        catch (Exception ex)
        {
            ErrorMessage = $"Mic error: {ex.Message}";
        }
        finally
        {
            _pauseTimer?.Dispose();
            _pauseTimer = null;
            IsListening = false;
        }

        // Auto-translate if we captured speech
        if (!string.IsNullOrWhiteSpace(InputText))
            await TranslateAsync();
    }

    // ── Translate ──────────────────────────────────────────────────────────
    [RelayCommand]
    private async Task TranslateAsync()
    {
        if (string.IsNullOrWhiteSpace(InputText)) return;

        IsLoading = true;
        ErrorMessage = string.Empty;

        try
        {
            var lang = DetectLanguage(InputText);
            TranslationResultItem item;

            if (lang == "Kannada")
            {
                var result = await _api.ReverseTranslateAsync(InputText);
                if (result == null) return;

                var entry = new ConversationEntry
                {
                    InputText = InputText,
                    Language = InputLanguage.Kannada,
                    KannadaRomanized = InputText,
                    MeaningHindi = result.MeaningHindi,
                    MeaningEnglish = result.MeaningEnglish
                };
                entry = await _db.SaveConversationAsync(entry);

                item = BuildItem(entry.Id, InputText, InputText, string.Empty,
                    result.MeaningHindi, result.MeaningEnglish, result.ProviderUsed);
            }
            else
            {
                var result = await _api.TranslateAsync(InputText, lang);
                if (result == null) return;

                var entry = new ConversationEntry
                {
                    InputText = InputText,
                    Language = lang == "Hindi" ? InputLanguage.Hindi : InputLanguage.English,
                    KannadaRomanized = result.KannadaRomanized,
                    KannadaHindiScript = result.KannadaHindiScript,
                    MeaningHindi = result.LiteralMeaning,
                    MeaningEnglish = result.LiteralMeaning
                };
                entry = await _db.SaveConversationAsync(entry);

                item = BuildItem(entry.Id, InputText,
                    result.KannadaRomanized, result.KannadaHindiScript,
                    string.Empty, string.Empty, result.ProviderUsed);
            }

            Results.Insert(0, item);
            HasResults = true;
            InputText = string.Empty;
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message.Contains("refused") || ex.Message.Contains("connect")
                ? "Cannot connect to server. Tap ⚙ to check Settings."
                : $"Error: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    private TranslationResultItem BuildItem(int entryId, string input,
        string romanized, string hindiScript, string meaningHindi, string meaningEnglish, string provider)
    {
        var item = new TranslationResultItem
        {
            EntryId = entryId,
            InputText = input,
            KannadaRomanized = romanized,
            KannadaHindiScript = hindiScript,
            MeaningHindi = meaningHindi,
            MeaningEnglish = meaningEnglish,
            ProviderUsed = provider
        };

        item.DeleteCommand = new RelayCommand(() =>
        {
            Results.Remove(item);
            HasResults = Results.Count > 0;
        });

        item.ListenCommand = new AsyncRelayCommand(async () =>
        {
            try { await _audio.PlayKannadaAsync(item.KannadaRomanized); }
            catch { }
        });

        item.ToggleFavoriteCommand = new AsyncRelayCommand(async () =>
        {
            await _db.ToggleFavoriteAsync(item.EntryId);
            item.IsFavorite = !item.IsFavorite;
        });

        return item;
    }

    // ── Clear all results ──────────────────────────────────────────────────
    [RelayCommand]
    private void ClearAll()
    {
        Results.Clear();
        HasResults = false;
        InputText = string.Empty;
        ErrorMessage = string.Empty;
        _listenCts?.Cancel();
        IsListening = false;
        _audio.Stop();
    }
}
