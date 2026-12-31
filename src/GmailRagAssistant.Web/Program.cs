using GmailRagAssistant.Agents.DependencyInjection;
using GmailRagAssistant.Core.DependencyInjection;
using GmailRagAssistant.McpServer.DependencyInjection;
using GmailRagAssistant.McpServer.Tools;
using GmailRagAssistant.Web.Components;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddGmailRagAssistantCore(builder.Configuration, builder.Environment.ContentRootPath);
builder.Services.AddGmailRagAssistantAgents();
builder.Services.AddGmailRagAssistantMcpServer();

// Hosts the Azure Blob/AI Search MCP server in-process on /mcp. RagIngestionAgent and RagQaAgent
// connect to it as an MCP client over loopback HTTP (see Mcp:Endpoint in appsettings.json) - this
// is the only path in the codebase that reaches Blob Storage/AI Search, per the app's design.
builder.Services.AddMcpServer()
    .WithHttpTransport(o => o.Stateless = true)
    .WithTools<AzureRagTools>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();


app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.MapMcp("/mcp");

app.Run();
