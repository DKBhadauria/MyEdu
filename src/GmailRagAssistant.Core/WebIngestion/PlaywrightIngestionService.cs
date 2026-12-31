using Microsoft.Extensions.Logging;
using Microsoft.Playwright;

namespace GmailRagAssistant.Core.WebIngestion;

public sealed class PlaywrightIngestionService : IPlaywrightIngestionService
{
    private readonly ILogger<PlaywrightIngestionService> _logger;

    public PlaywrightIngestionService(ILogger<PlaywrightIngestionService> logger)
    {
        _logger = logger;
    }

    public async Task<string> FetchPageTextAsync(string url, CancellationToken cancellationToken = default)
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true });
        var page = await browser.NewPageAsync();

        try
        {
            await page.GotoAsync(url, new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle, Timeout = 30_000 });
            var text = await page.InnerTextAsync("body");
            return text.Trim();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to render '{Url}' with Playwright.", url);
            throw;
        }
        finally
        {
            await page.CloseAsync();
        }
    }
}
