using DevAssistant.Application.Abstractions;
using DevAssistant.Application.Models;
using DevAssistant.Domain.Enums;
using DevAssistant.Infrastructure.Git;
using DevAssistant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DevAssistant.Web.Endpoints;

/// <summary>
/// Endpoints for publishing any local folder on this machine to a Git
/// remote. Credentials are never accepted over the API: they are read
/// from the local credentials file by the server.
/// </summary>
public static class GitEndpoints
{
    public static IEndpointRouteBuilder MapGitEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/git")
            .WithTags("Git");

        // Reports which hosts have credentials configured. No tokens.
        group.MapGet("/credentials", async (
            IGitCredentialProvider credentialProvider,
            CancellationToken cancellationToken) =>
        {
            var info = await credentialProvider.DescribeAsync(
                cancellationToken);

            return Results.Ok(info);
        });

        // Audit trail of previous publishes. The stored log is redacted.
        group.MapGet("/history", async (
            DevAssistantDbContext dbContext,
            int? take,
            CancellationToken cancellationToken) =>
        {
            var limit = Math.Clamp(take ?? 20, 1, 200);

            var operations = await dbContext.GitPublishOperations
                .AsNoTracking()
                .OrderByDescending(x => x.StartedAtUtc)
                .Take(limit)
                .Select(x => new
                {
                    x.Id,
                    x.LocalPath,
                    x.RemoteUrl,
                    x.Branch,
                    x.CommitMessage,
                    x.CommitSha,
                    x.Status,
                    x.FilesCommitted,
                    x.ErrorMessage,
                    x.StartedAtUtc,
                    x.CompletedAtUtc
                })
                .ToListAsync(cancellationToken);

            return Results.Ok(operations);
        });

        // Previews what a publish would do, without changing anything.
        group.MapGet("/inspect", async (
            string path,
            IGitPublishService publishService,
            CancellationToken cancellationToken) =>
        {
            var status = await publishService.InspectAsync(
                path,
                cancellationToken);

            return Results.Ok(status);
        });

        // Publishes immediately and waits for the result.
        group.MapPost("/publish", async (
            GitPublishRequest request,
            IGitPublishService publishService,
            CancellationToken cancellationToken) =>
        {
            var result = await publishService.PublishAsync(
                request,
                cancellationToken);

            return result.Succeeded
                ? Results.Ok(result)
                : Results.BadRequest(result);
        });

        // Queues the publish as a background task instead of waiting.
        group.MapPost("/publish/queue", async (
            GitPublishRequest request,
            ITaskCoordinator coordinator,
            CancellationToken cancellationToken) =>
        {
            var folderName = string.IsNullOrWhiteSpace(request.LocalPath)
                ? "project"
                : new DirectoryInfo(
                    request.LocalPath.TrimEnd(
                        Path.DirectorySeparatorChar,
                        Path.AltDirectorySeparatorChar)).Name;

            try
            {
                var task = await coordinator.CreateAsync(
                    new CreateTaskRequest
                    {
                        TaskType = TaskType.GitPublish,
                        Title = $"Publish {folderName}",
                        Description =
                            "Publish " + request.LocalPath +
                            " to " + GitSecretRedactor.StripCredentials(
                                request.RemoteUrl),
                        RequestedScope =
                            GitPublishTaskHandler.Serialize(request)
                    },
                    cancellationToken);

                return Results.Created($"/api/tasks/{task.Id}", task);
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        });

        return endpoints;
    }
}
