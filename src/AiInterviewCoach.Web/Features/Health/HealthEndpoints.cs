using Microsoft.Extensions.Diagnostics.HealthChecks;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AiInterviewCoach.Web.Features.Health;

/// <summary>
/// Registers health check Minimal API endpoints.
/// Exposes both /health (JSON) and /health/live (simple text).
/// </summary>
public static class HealthEndpoints
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
        Converters = { new JsonStringEnumConverter() }
    };

    public static IEndpointRouteBuilder MapHealthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/health")
                       .WithTags("Health")
                       .WithDescription("Health check endpoints for monitoring and orchestration.");

        // Full health check with structured JSON response
        group.MapGet("/", async (HealthCheckService healthCheckService, HttpContext context) =>
        {
            var report = await healthCheckService.CheckHealthAsync();

            var response = new HealthResponse(
                Status: report.Status.ToString(),
                Timestamp: DateTime.UtcNow,
                Checks: report.Entries.Select(e => new HealthEntry(
                    Name: e.Key,
                    Status: e.Value.Status.ToString(),
                    Description: e.Value.Description,
                    DurationMs: (long)e.Value.Duration.TotalMilliseconds
                )).ToArray()
            );

            context.Response.ContentType = "application/json";
            context.Response.StatusCode = report.Status == HealthStatus.Healthy ? 200 : 503;
            await context.Response.WriteAsync(
                JsonSerializer.Serialize(response, JsonOptions));
        })
        .WithName("GetHealth")
        .WithSummary("Returns full health status with individual check details.");

        // Simple liveness probe (plain text — useful for load balancer pings)
        group.MapGet("/live", () => Results.Ok(new { status = "alive", utc = DateTime.UtcNow }))
             .WithName("GetLiveness")
             .WithSummary("Simple liveness probe. Returns 200 if process is alive.");

        return app;
    }
}

// Response models
internal sealed record HealthResponse(
    string Status,
    DateTime Timestamp,
    HealthEntry[] Checks);

internal sealed record HealthEntry(
    string Name,
    string Status,
    string? Description,
    long DurationMs);
