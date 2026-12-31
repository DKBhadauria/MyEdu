using Microsoft.Playwright;
using System;
using System.Threading.Tasks;

namespace BookingAIAgent.Services
{
    public class BookingTools
    {
        private readonly IPage _page;

        public BookingTools(IPage page)
        {
            _page = page;
        }

        public async Task<object> SetCityAsync(string city)
        {
            // Example flow: adjust selectors according to live site
            // Click city selector
            await _page.ClickAsync("text=Select your region");
            await _page.FillAsync("input[placeholder='Search for your city']", city);
            await _page.ClickAsync($"text=\"{city}\"");
            return new { success = true, city };
        }

        public async Task<object> SearchMovieAsync(string movieName)
        {
            await _page.ClickAsync("a[aria-label='Movies']");
            await _page.FillAsync("input[placeholder='Search for Movies, Events, Plays, Sports and Activities']", movieName);
            await _page.ClickAsync($"text=\"{movieName}\"");
            return new { success = true, movie = movieName };
        }

        public async Task<object> SelectDateAsync(string dateDisplay)
        {
            // Example: click on date element by text (e.g. "Today", "Tomorrow" or specific date)
            await _page.ClickAsync($"text=\"{dateDisplay}\"");
            return new { success = true, date = dateDisplay };
        }

        public async Task<object> SelectShowTimeAsync(string time)
        {
            // Click a showtime span / button containing time text
            await _page.ClickAsync($"text=\"{time}\"");
            return new { success = true, time };
        }

        public async Task<object> SelectSeatsAsync(int count)
        {
            // On seat layout: click seats with available CSS class
            // (Selectors will be custom based on BookMyShow layout)
            for (int i = 0; i < count; i++)
            {
                var seat = await _page.QuerySelectorAsync(".available-seat-selector");
                if (seat == null)
                {
                    throw new Exception("Not enough seats available.");
                }
                await seat.ClickAsync();
            }

            // click proceed button
            await _page.ClickAsync("button:has-text('Proceed')");
            return new { success = true, seats = count };
        }

        public async Task<object> GoToCheckoutAsync()
        {
            // Typically after seats selection, BMS goes to summary/payment
            // You might need an extra 'Proceed to pay' click
            // But DO NOT complete payment.
            return new { success = true, reachedPayment = true };
        }
    }

}
