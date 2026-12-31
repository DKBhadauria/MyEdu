using BookingAIAgent.Models;
using BookingAIAgent.Services;
using OpenAI;
using OpenAI.Assistants;
using OpenAI.Chat;
using System.Data;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BookingAIAgent
{
    public class BookingAgent
    {
        private readonly OpenAIClient _client;
        private readonly BookingTools _tools;
        private readonly BookingContext _ctx;
        private readonly string _model;

        public BookingAgent(OpenAIClient client, BookingTools tools, BookingContext ctx, string model)
        {
            _client = client;
            _tools = tools;
            _ctx = ctx;
            _model = model;
        }

        public async Task RunAsync(string userPrompt)
        {
            var messages = new List<ChatMessage>
        {
            new SystemChatMessage("You are a movie ticket booking assistant for BookMyShow India. " +
                                      "Ask the user for missing details (city, date, showtime, number of tickets, seat preference) before calling tools. " +
                                      "You must stop when tickets are selected and the payment page is reached, and never attempt payment."),
            new UserChatMessage(userPrompt)
        };

            // Define tools metadata for the model
            var tools = new List<ChatTool>
            {
                ChatTool.CreateFunctionTool(
        functionName: "set_city",
        functionDescription: "Set the user's city on BookMyShow.",
        functionParameters: new BinaryData( JsonSerializer.SerializeToNode(new
        {
            type = "object",
            properties = new
            {
                city = new { type = "string", description = "City name, e.g. Bangalore" }
            },
            required = new[] { "city" }
        }))
    ),





            ChatTool.CreateFunction(
                name: "set_city",
                description: "Set the user's city on BookMyShow.",
                parameters: BinaryData.FromObjectAsJson(new
                {
                    type = "object",
                    properties = new
                    {
                        city = new { type = "string", description = "City name, e.g. Bangalore" }
                    },
                    required = new[] { "city" }
                })
            ),
            ToolDefinition.CreateFunction(
                name: "search_movie",
                description: "Search for a movie by name after city is set.",
                parameters: BinaryData.FromObjectAsJson(new
                {
                    type = "object",
                    properties = new
                    {
                        movieName = new { type = "string", description = "Movie title as shown on BookMyShow" }
                    },
                    required = new[] { "movieName" }
                })
            ),
            ToolDefinition.CreateFunction(
                name: "select_date",
                description: "Select the show date (Today, Tomorrow, or a specific date label).",
                parameters: BinaryData.FromObjectAsJson(new
                {
                    type = "object",
                    properties = new
                    {
                        dateDisplay = new { type = "string", description = "Label shown on site, e.g. 'Tomorrow'" }
                    },
                    required = new[] { "dateDisplay" }
                })
            ),
            ToolDefinition.CreateFunction(
                name: "select_showtime",
                description: "Select showtime by exact time label.",
                parameters: BinaryData.FromObjectAsJson(new
                {
                    type = "object",
                    properties = new
                    {
                        time = new { type = "string", description = "Time label like '7:30 PM'" }
                    },
                    required = new[] { "time" }
                })
            ),
            ToolDefinition.CreateFunction(
                name: "select_seats",
                description: "Select a number of seats on current layout and proceed.",
                parameters: BinaryData.FromObjectAsJson(new
                {
                    type = "object",
                    properties = new
                    {
                        count = new { type = "integer", description = "Number of seats", minimum = 1 }
                    },
                    required = new[] { "count" }
                })
            ),
            ToolDefinition.CreateFunction(
                name: "go_to_checkout",
                description: "After seats selected, go to payment/checkout page without paying.",
                parameters: BinaryData.FromObjectAsJson(new
                {
                    type = "object",
                    properties = new { },
                    required = Array.Empty<string>()
                })
            )
        };

            while (true)
            {
                // Include a short summary of current context
                messages.Add(new SystemChatMessage(
                    $"Current booking context: Movie={_ctx.MovieName}, City={_ctx.City}, Date={_ctx.Date}, " +
                    $"ShowTime={_ctx.ShowTime}, Tickets={_ctx.Tickets}, SeatPreference={_ctx.SeatPreference}"));

                var chatOptions = new ChatCompletionOptions
                {
                    Tools = { tools },
                    ToolChoice = ToolChoice.Auto
                };

                var response = await _client.Chat.Completions.CreateAsync(
                    model: _model,
                    messages: messages,
                    options: chatOptions);

                var msg = response.Value.Choices[0].Message;

                if (msg.ToolCalls.Count == 0)
                {
                    Console.WriteLine(msg.Content[0].Text);
                    break;
                }

                foreach (var toolCall in msg.ToolCalls)
                {
                    var name = toolCall.FunctionName;
                    var argsJson = toolCall.FunctionArguments;
                    var result = await DispatchToolAsync(name, argsJson);

                    messages.Add(msg);
                    messages.Add(new ToolChatMessage(
                        toolCallId: toolCall.Id,
                        content: JsonSerializer.Serialize(result)));
                }
            }
        }

        private async Task<object> DispatchToolAsync(string name, string argsJson)
        {
            var doc = JsonDocument.Parse(argsJson);
            switch (name)
            {
                case "set_city":
                    var city = doc.RootElement.GetProperty("city").GetString()!;
                    _ctx.City = city;
                    return await _tools.SetCityAsync(city);

                case "search_movie":
                    var movie = doc.RootElement.GetProperty("movieName").GetString()!;
                    _ctx.MovieName = movie;
                    return await _tools.SearchMovieAsync(movie);

                case "select_date":
                    var dateDisplay = doc.RootElement.GetProperty("dateDisplay").GetString()!;
                    _ctx.Date = dateDisplay;
                    return await _tools.SelectDateAsync(dateDisplay);

                case "select_showtime":
                    var time = doc.RootElement.GetProperty("time").GetString()!;
                    _ctx.ShowTime = time;
                    return await _tools.SelectShowTimeAsync(time);

                case "select_seats":
                    var count = doc.RootElement.GetProperty("count").GetInt32();
                    _ctx.Tickets = count;
                    return await _tools.SelectSeatsAsync(count);

                case "go_to_checkout":
                    return await _tools.GoToCheckoutAsync();

                default:
                    throw new NotSupportedException($"Unknown tool {name}");
            }
        }
    }

}
