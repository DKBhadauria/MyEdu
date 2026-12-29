using MedicalAI.MCP;
using MedicalAI.MCP.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();
builder.Services.AddSingleton<AnalyticsService>();
builder.Services.AddSingleton<AnalyticsMcpServer>();
var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.MapGet("/mcp/scores", async (
    AnalyticsMcpServer server) =>
{
    return await server.GetLearnerScores();
});

app.MapGet("/mcp/weaknesses", async (
    AnalyticsMcpServer server) =>
{
    return await server.GetWeaknessTrends();
});

app.MapGet("/mcp/specialties", async (
    AnalyticsMcpServer server) =>
{
    return await server.GetSpecialtyPerformance();
});

app.MapGet("/mcp/search/{specialty}",
async (
    string specialty,
    AnalyticsMcpServer server) =>
{
    return await server
        .SearchPastWeaknesses(specialty);
});

app.Run();

