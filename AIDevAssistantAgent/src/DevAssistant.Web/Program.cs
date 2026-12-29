using DevAssistant.Application.Abstractions;
using DevAssistant.Application.Models;
using DevAssistant.Infrastructure.Git;
using DevAssistant.Infrastructure.Options;
using DevAssistant.Infrastructure.Persistence;
using DevAssistant.Infrastructure.Queues;
using DevAssistant.Infrastructure.Services;
using DevAssistant.Web.Background;
using DevAssistant.Web.Components;
using DevAssistant.Web.Endpoints;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;


var builder = WebApplication.CreateBuilder(args);
// Configure local SQLite database
var dataDirectory = Path.GetFullPath(
    Path.Combine(builder.Environment.ContentRootPath, "..", "..", "data"));
Directory.CreateDirectory(dataDirectory);
var databasePath = Path.Combine(dataDirectory, "devassistant.db");
builder.Services.AddDbContext<DevAssistantDbContext>(options =>
    options.UseSqlite($"Data Source={databasePath}"));


// Configure application logging
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.AddDebug();

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();


// Ollama configuration
builder.Services.Configure<OllamaOptions>(
    builder.Configuration.GetSection("Ollama"));

// Ollama HTTP client and health-check service
builder.Services.AddHttpClient<
    IOllamaHealthCheckService,
    OllamaHealthCheckService>((serviceProvider, client) =>
    {
        var options = serviceProvider
            .GetRequiredService<IOptions<OllamaOptions>>()
            .Value;

        var baseUrl = options.BaseUrl.TrimEnd('/') + "/";

        client.BaseAddress = new Uri(baseUrl);

        client.Timeout = TimeSpan.FromSeconds(
            options.TimeoutSeconds);
    });

// Application settings service
builder.Services.AddScoped<IApplicationSettingsService, ApplicationSettingsService>();
builder.Services.AddSingleton<ITaskQueue>( _ => new BackgroundTaskQueue(capacity: 20));
builder.Services.AddScoped<IBackgroundTaskProcessor, BackgroundTaskProcessor>();

builder.Services.Configure<TaskExecutionOptions>(
    builder.Configuration.GetSection(TaskExecutionOptions.SectionName));

// Git publishing: runs git locally, reads credentials from a local file.
builder.Services.Configure<GitOptions>(
    builder.Configuration.GetSection(GitOptions.SectionName));
builder.Services.AddSingleton<IGitCommandRunner, GitCommandRunner>();
builder.Services.AddSingleton<IGitCredentialProvider, FileGitCredentialProvider>();
builder.Services.AddScoped<IGitPublishService, GitPublishService>();
builder.Services.AddScoped<ITaskHandler, GitPublishTaskHandler>();
builder.Services.AddSingleton<ITaskCancellationRegistry, TaskCancellationRegistry>();
builder.Services.AddScoped<ITaskCoordinator, TaskCoordinator>();
builder.Services.AddScoped<TaskRecoveryService>();
builder.Services.AddHostedService<BackgroundTaskWorker>();


var app = builder.Build();
// Apply pending database migrations during application startup
await using (var scope = app.Services.CreateAsyncScope())
{
    var dbContext = scope.ServiceProvider
        .GetRequiredService<DevAssistantDbContext>();

    app.Logger.LogInformation("Applying database migrations...");

    await dbContext.Database.MigrateAsync();

    app.Logger.LogInformation("Database migration check completed.");
}


// Application startup log
app.Logger.LogInformation(
    "Personal AI Development Assistant started. Environment: {EnvironmentName}",
    app.Environment.EnvironmentName);


// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();


// Basic application health endpoint
app.MapGet("/api/system/health", (
    ILogger<Program> logger) =>
{
    logger.LogInformation("System health endpoint requested");

    return Results.Ok(new
    {
        Application = "DevAssistant",
        Status = "Healthy",
        Timestamp = DateTimeOffset.UtcNow
    });
});

app.MapGet("/api/system/ollama", async (
    IOllamaHealthCheckService ollamaHealthCheckService,
    CancellationToken cancellationToken) =>
{
    var result = await ollamaHealthCheckService.CheckAsync(
        cancellationToken);

    return Results.Ok(result);
});

// Application settings API
var settingsGroup = app.MapGroup("/api/settings");

settingsGroup.MapGet("", async (
    IApplicationSettingsService settingsService,
    CancellationToken cancellationToken) =>
{
    var settings = await settingsService.GetAsync(
        cancellationToken);

    return Results.Ok(settings);
});

settingsGroup.MapPut("", async (
    ApplicationSettingsDto request,
    IApplicationSettingsService settingsService,
    CancellationToken cancellationToken) =>
{
    try
    {
        await settingsService.UpdateAsync(
            request.DisplayName,
            cancellationToken);

        return Results.NoContent();
    }
    catch (ArgumentException ex)
    {
        return Results.ValidationProblem(
            new Dictionary<string, string[]>
            {
                ["displayName"] = [ex.Message]
            });
    }
});

app.MapTaskEndpoints();
app.MapGitEndpoints();

app.Run();
