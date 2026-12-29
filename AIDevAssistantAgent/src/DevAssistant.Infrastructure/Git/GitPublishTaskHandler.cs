using System.Text.Json;
using DevAssistant.Application.Abstractions;
using DevAssistant.Application.Models;
using DevAssistant.Domain.Entities;
using DevAssistant.Domain.Enums;
using DevAssistant.Infrastructure.Persistence;
using Microsoft.Extensions.Logging;

namespace DevAssistant.Infrastructure.Git;

/// <summary>
/// Runs a Git publish as a queued background task, so the UI stays
/// responsive and every attempt is recorded alongside other agent work.
/// The request is carried on <see cref="DeveloperTask.RequestedScope"/>
/// as JSON.
/// </summary>
public sealed class GitPublishTaskHandler : ITaskHandler
{
    public static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly IGitPublishService _publishService;
    private readonly DevAssistantDbContext _dbContext;
    private readonly ILogger<GitPublishTaskHandler> _logger;

    public GitPublishTaskHandler(
        IGitPublishService publishService,
        DevAssistantDbContext dbContext,
        ILogger<GitPublishTaskHandler> logger)
    {
        _publishService = publishService;
        _dbContext = dbContext;
        _logger = logger;
    }

    public TaskType SupportedTaskType => TaskType.GitPublish;

    public async Task ExecuteAsync(
        DeveloperTask developerTask,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(developerTask);

        var request = Deserialize(developerTask.RequestedScope);

        if (request is null)
        {
            throw new InvalidOperationException(
                "The task does not carry a valid Git publish request.");
        }

        var operation = new GitPublishOperation
        {
            DeveloperTaskId = developerTask.Id,
            RepositoryId = developerTask.RepositoryId,
            LocalPath = request.LocalPath,
            RemoteUrl = GitSecretRedactor.StripCredentials(request.RemoteUrl),
            Branch = request.Branch,
            CommitMessage = request.CommitMessage,
            Status = GitPublishStatus.Running,
            StartedAtUtc = DateTime.UtcNow
        };

        _dbContext.GitPublishOperations.Add(operation);

        await _dbContext.SaveChangesAsync(cancellationToken);

        GitPublishResult result;

        try
        {
            result = await _publishService.PublishAsync(
                request,
                cancellationToken);
        }
        catch (OperationCanceledException)
        {
            operation.Status = GitPublishStatus.Failed;
            operation.ErrorMessage = "The publish was cancelled.";
            operation.CompletedAtUtc = DateTime.UtcNow;

            await _dbContext.SaveChangesAsync(CancellationToken.None);

            throw;
        }

        operation.Status = result.Status;
        operation.CommitSha = result.CommitSha;
        operation.FilesCommitted = result.FilesCommitted;
        operation.ErrorMessage = result.ErrorMessage;
        operation.CompletedAtUtc = DateTime.UtcNow;
        operation.Log = Truncate(
            string.Join(Environment.NewLine, result.Log),
            8000);

        await _dbContext.SaveChangesAsync(CancellationToken.None);

        if (!result.Succeeded)
        {
            _logger.LogWarning(
                "Git publish for task {TaskId} failed: {Error}",
                developerTask.Id,
                result.ErrorMessage);

            // Surfaces the task as Failed through the normal pipeline.
            throw new InvalidOperationException(
                result.ErrorMessage ?? "The Git publish failed.");
        }

        _logger.LogInformation(
            "Git publish for task {TaskId} finished with status {Status}.",
            developerTask.Id,
            result.Status);
    }

    /// <summary>
    /// Serialises a request for storage on a developer task.
    /// </summary>
    public static string Serialize(GitPublishRequest request)
    {
        return JsonSerializer.Serialize(request, SerializerOptions);
    }

    public static GitPublishRequest? Deserialize(string? requestedScope)
    {
        if (string.IsNullOrWhiteSpace(requestedScope))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<GitPublishRequest>(
                requestedScope,
                SerializerOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string Truncate(string value, int maxLength)
    {
        return value.Length <= maxLength
            ? value
            : value[..maxLength];
    }
}
