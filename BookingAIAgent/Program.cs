using BookingAIAgent.Models;
using BookingAIAgent.Services;
using Microsoft.Extensions.Configuration;
using OpenAI;
using System.Threading.Tasks;

internal class Program
{
    private static async Task Main(string[] args)
    {
        var config = new ConfigurationBuilder()
            .AddJsonFile("appsettings.json", optional: true)
            .AddEnvironmentVariables()
            .Build();

        var apiKey = config["OpenAI:ApiKey"] ?? Environment.GetEnvironmentVariable("OPENAI_API_KEY");
        var model = config["OpenAI:Model"] ?? "gpt-4.1-mini";

        if (string.IsNullOrEmpty(apiKey))
        {
            Console.WriteLine("Set OpenAI API key in appsettings or OPENAI_API_KEY env var.");
            return;
        }

        Console.WriteLine("Enter your booking request (e.g. 'Book 2 tickets for Dune 2 in Bangalore tomorrow evening'):");
        var userPrompt = Console.ReadLine() ?? "";

        using var browserService = await BrowserService.CreateAsync();
        await browserService.OpenBookMyShowAsync();

        var bookingTools = new BookingTools(browserService.Page);
        var ctx = new BookingContext();
        var client = new OpenAIClient(apiKey);
        var agent = new BookingAgent(client, bookingTools, ctx, model);

        await agent.RunAsync(userPrompt);

        Console.WriteLine("Flow complete. Browser will stay open at payment page for manual payment.");
        Console.ReadLine();
    }
}
