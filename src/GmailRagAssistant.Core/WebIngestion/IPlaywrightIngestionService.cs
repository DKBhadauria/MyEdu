namespace GmailRagAssistant.Core.WebIngestion;

/// <summary>
/// Renders a URL with headless Chromium (via Playwright) and extracts its visible text, for
/// pages a plain HTTP GET can't read (JS-heavy sites). The extracted text is handed to
/// RagIngestionAgent, which indexes it through the same pipeline as an uploaded file.
/// </summary>
public interface IPlaywrightIngestionService
{
    Task<string> FetchPageTextAsync(string url, CancellationToken cancellationToken = default);
}
