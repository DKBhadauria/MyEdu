using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace AiInterviewCoach.Web.Features.Health;

/// <summary>
/// Application liveness health check.
/// Confirms the application process is running and responsive.
/// </summary>
public sealed class ApplicationHealthCheck : IHealthCheck
{
    private static readonly string Version =
        typeof(ApplicationHealthCheck).Assembly.GetName().Version?.ToString() ?? "1.0.0";

    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(
            HealthCheckResult.Healthy(
                description: "AI Interview Coach is running.",
                data: new Dictionary<string, object>
                {
                    ["version"] = Version,
                    ["environment"] = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Production",
                    ["utc"] = DateTime.UtcNow.ToString("o")
                }));
    }
}
