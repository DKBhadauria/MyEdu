using AiInterviewCoach.Application;
using AiInterviewCoach.Infrastructure;
using AiInterviewCoach.Web.Components;
using AiInterviewCoach.Web.Features.Health;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);

// ─── Structured Logging ───────────────────────────────────────────────────────
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.AddDebug();

// ─── Razor Components (Blazor Web App with Server interactivity) ──────────────
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// ─── ProblemDetails (RFC 7807 — structured error responses) ──────────────────
builder.Services.AddProblemDetails();

// ─── Authentication & Authorization ───────────────────────────────────────────
builder.Services.AddAuthentication(Microsoft.AspNetCore.Authentication.Cookies.CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/login";
        options.LogoutPath = "/api/auth/logout";
        options.ExpireTimeSpan = TimeSpan.FromDays(30);
    });

builder.Services.AddAuthorization();
builder.Services.AddCascadingAuthenticationState();

// ─── Health Checks ────────────────────────────────────────────────────────────
builder.Services.AddHealthChecks()
    .AddCheck<ApplicationHealthCheck>(
        "application",
        failureStatus: HealthStatus.Unhealthy,
        tags: ["live", "ready"])
    .AddDbContextCheck<AiInterviewCoach.Infrastructure.Persistence.AppDbContext>(
        "database_app",
        failureStatus: HealthStatus.Unhealthy,
        tags: ["ready"])
    .AddDbContextCheck<AiInterviewCoach.Infrastructure.Persistence.CandidateMemoryDbContext>(
        "database_memory",
        failureStatus: HealthStatus.Unhealthy,
        tags: ["ready"]);

// ─── Application Layer (use cases, interfaces) ────────────────────────────────
builder.Services.AddApplicationServices();

// ─── Infrastructure Layer (databases, LLM, RAG, documents) ───────────────────
builder.Services.AddInfrastructureServices(builder.Configuration);

// ─── CORS ─────────────────────────────────────────────────────────────────────
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        var origins = builder.Configuration
            .GetSection("AllowedOrigins")
            .Get<string[]>() ?? ["*"];
        policy.WithOrigins(origins)
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

var app = builder.Build();

// ─── Ensure SQLite Databases are Created / Migrated ───────────────────────────
using (var scope = app.Services.CreateScope())
{
    var appDb = scope.ServiceProvider.GetRequiredService<AiInterviewCoach.Infrastructure.Persistence.AppDbContext>();
    appDb.Database.Migrate();

    var memoryDb = scope.ServiceProvider.GetRequiredService<AiInterviewCoach.Infrastructure.Persistence.CandidateMemoryDbContext>();
    memoryDb.Database.Migrate();

    // Built-in knowledge documents (idempotent; also rebuilds vectors for volatile vector stores). Never throws.
    await scope.ServiceProvider.GetRequiredService<AiInterviewCoach.Application.Features.Knowledge.KnowledgeSeeder>().SeedAsync();
}

// ─── Exception Handling ───────────────────────────────────────────────────────
// In Development: detailed exception page
// In Production: RFC 7807 ProblemDetails JSON
app.UseExceptionHandler();
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);

if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}
else
{
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseAntiforgery();
app.UseCors();

app.UseAuthentication();
app.UseAuthorization();

// ─── Minimal API Endpoints ────────────────────────────────────────────────────
app.MapHealthEndpoints();
AiInterviewCoach.Web.Features.Auth.AuthEndpoints.MapAuthEndpoints(app);
AiInterviewCoach.Web.Features.Candidates.CandidateEndpoints.MapCandidateEndpoints(app);
// Phase 5:  app.MapDocumentEndpoints();
AiInterviewCoach.Web.Features.Questions.QuestionEndpoints.MapQuestionEndpoints(app);
AiInterviewCoach.Web.Features.Interviews.InterviewEndpoints.MapInterviewEndpoints(app);
AiInterviewCoach.Web.Features.Memory.MemoryEndpoints.MapMemoryEndpoints(app);
AiInterviewCoach.Web.Features.Knowledge.KnowledgeEndpoints.MapKnowledgeEndpoints(app);
// Phase 12: app.MapKnowledgeEndpoints();

// ─── Blazor ───────────────────────────────────────────────────────────────────
app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();

// Expose Program to integration test projects (WebApplicationFactory<Program>)
public partial class Program { }
