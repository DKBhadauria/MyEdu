using Microsoft.Playwright;
using System.Threading.Tasks;

namespace BookingAIAgent.Services
{
    public class BrowserService : IAsyncDisposable
    {
        private readonly IPlaywright _playwright;
        private readonly IBrowser _browser;
        public IPage Page { get; }

        private BrowserService(IPlaywright playwright, IBrowser browser, IPage page)
        {
            _playwright = playwright;
            _browser = browser;
            Page = page;
        }

        public static async Task<BrowserService> CreateAsync()
        {
            var playwright = await Playwright.CreateAsync();
            var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
            {
                Headless = false // keep visible while developing
            });

            var page = await browser.NewPageAsync();
            return new BrowserService(playwright, browser, page);
        }

        public async Task OpenBookMyShowAsync()
        {
            await Page.GotoAsync("https://in.bookmyshow.com/", new PageGotoOptions
            {
                WaitUntil = WaitUntilState.NetworkIdle
            });
        }

        public async ValueTask DisposeAsync()
        {
            await _browser.CloseAsync();
            _playwright.Dispose();
        }
    }

}
