namespace KannadaTutor.App.Services;

public class AudioService
{
    private CancellationTokenSource? _cts;

    // Speak using the device's built-in TTS engine (free, no API key needed).
    // Tries Kannada locale first; falls back to default locale if unavailable.
    public async Task PlayKannadaAsync(string kannadaText, string? cachedPath = null)
    {
        _cts?.Cancel();
        _cts = new CancellationTokenSource();

        var locales = await TextToSpeech.Default.GetLocalesAsync();
        var kannada = locales.FirstOrDefault(l =>
            l.Language.StartsWith("kn", StringComparison.OrdinalIgnoreCase));

        var options = new SpeechOptions
        {
            Locale = kannada,   // null = system default if Kannada not installed
            Volume = 1.0f,
            Pitch = 1.0f
        };

        await TextToSpeech.Default.SpeakAsync(kannadaText, options, _cts.Token);
    }

    // Same signature as before — entryId kept for future Google Cloud TTS caching.
    public async Task<string?> SaveAndPlayAudioAsync(string kannadaText, int entryId)
    {
        await PlayKannadaAsync(kannadaText);
        return null; // no file cached when using platform TTS
    }

    public void Stop()
    {
        _cts?.Cancel();
    }
}
