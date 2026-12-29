using DevAssistant.Application.Abstractions;
using DevAssistant.Domain.Entities;
using DevAssistant.Domain.Enums;
using DevAssistant.Infrastructure.Options;
using DevAssistant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Diagnostics;
using DomainTaskStatus = DevAssistant.Domain.Enums.TaskStatus;

namespace DevAssistant.Infrastructure.Services;

public sealed class BackgroundTaskProcessor : IBackgroundTaskProcessor
{
    private readonly DevAssistantDbContext _dbContext;
    private readonly OllamaOptions _ollamaOptions;
    private readonly TaskExecutionOptions _executionOptions;
    private readonly IEnumerable<ITaskHandler> _handlers;
    private readonly ILogger<BackgroundTaskProcessor> _logger;

    public BackgroundTaskProcessor(
        DevAssistantDbContext dbContext,
        IOptions<OllamaOptions> ollamaOptions,
        IOptions<TaskExecutionOptions> executionOptions,
        IEnumerable<ITaskHandler> handlers,
        ILogger<BackgroundTaskProcessor> logger)
    {
        _dbContext = dbContext;
        _ollamaOptions = ollamaOptions.Value;
        _executionOptions = executionOptions.Value;
        _handlers = handlers;
        _logger = logger;
    }

    public async Task ProcessAsync(
        int taskId,
        CancellationToken cancellationToken = default)
    {
        var developerTask = await _dbContext.DeveloperTasks
            .FirstOrDefaultAsync(
                x => x.Id == taskId,
                cancellationToken);

        if (developerTask is null)
        {
            _logger.LogWarning("Task {TaskId} was not found.", taskId);
            return;
        }

        // A queued task may have been cancelled while waiting in the queue.
        if (developerTask.Status != DomainTaskStatus.Queued)
        {
            _logger.LogInformation(
                "Skipping task {TaskId} because its status is {Status}.",
                taskId,
                developerTask.Status);

            return;
        }

        var handler = _handlers.FirstOrDefault(
            x => x.SupportedTaskType == developerTask.TaskType);

        var stopwatch = Stopwatch.StartNew();
        var startedAtUtc = DateTime.UtcNow;

        var run = new AgentRun
        {
            DeveloperTaskId = developerTask.Id,
            ModelName = _ollamaOptions.Model,
            Status = AgentRunStatus.Running,
            StartedAtUtc = startedAtUtc
        };

        developerTask.Status = DomainTaskStatus.Running;
        developerTask.StartedAtUtc = startedAtUtc;

        _dbContext.AgentRuns.Add(run);

        await _dbContext.SaveChangesAsync(cancellationToken);

        if (handler is null)
        {
            await CompleteAsFailedAsync(
                developerTask,
                run,
                stopwatch,
                "No execution handler is registered for task type " +
                $"'{developerTask.TaskType}'.");

            return;
        }

        var initializeStep = CreateStep(
            run.Id,
            AgentRunStepType.Initialize,
            "Initialize task",
            AgentRunStepStatus.Completed,
            1,
            startedAtUtc,
            DateTime.UtcNow,
            "Task loaded and execution run initialized.");

        var validationStep = CreateStep(
            run.Id,
            AgentRunStepType.ValidateRequest,
            "Validate task support",
            AgentRunStepStatus.Completed,
            2,
            DateTime.UtcNow,
            DateTime.UtcNow,
            "A handler is registered for this task type.");

        var executionStep = CreateStep(
            run.Id,
            AgentRunStepType.ModelExecution,
            "Execute task handler",
            AgentRunStepStatus.Running,
            3,
            DateTime.UtcNow,
            null,
            null);

        _dbContext.AgentRunSteps.AddRange(
            initializeStep,
            validationStep,
            executionStep);

        await _dbContext.SaveChangesAsync(cancellationToken);

        using var timeoutCts = new CancellationTokenSource(
            TimeSpan.FromSeconds(
                Math.Max(1, _executionOptions.TimeoutSeconds)));

        using var linkedCts =
            CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken,
                timeoutCts.Token);

        try
        {
            await handler.ExecuteAsync(
                developerTask,
                linkedCts.Token);

            stopwatch.Stop();

            var completedAtUtc = DateTime.UtcNow;

            executionStep.Status = AgentRunStepStatus.Completed;
            executionStep.CompletedAtUtc = completedAtUtc;
            executionStep.ResultSummary = "Task handler completed.";

            developerTask.Status = DomainTaskStatus.Completed;
            developerTask.CompletedAtUtc = completedAtUtc;

            run.Status = AgentRunStatus.Completed;
            run.CompletedAtUtc = completedAtUtc;
            run.DurationMilliseconds = stopwatch.ElapsedMilliseconds;

            await _dbContext.SaveChangesAsync(CancellationToken.None);

            _logger.LogInformation(
                "Task {TaskId} completed successfully.",
                taskId);
        }
        catch (OperationCanceledException)
            when (timeoutCts.IsCancellationRequested &&
                  !cancellationToken.IsCancellationRequested)
        {
            stopwatch.Stop();

            var completedAtUtc = DateTime.UtcNow;

            executionStep.Status = AgentRunStepStatus.Failed;
            executionStep.CompletedAtUtc = completedAtUtc;
            executionStep.ErrorMessage = "Task execution timed out.";

            developerTask.Status = DomainTaskStatus.TimedOut;
            developerTask.CompletedAtUtc = completedAtUtc;

            run.Status = AgentRunStatus.TimedOut;
            run.CompletedAtUtc = completedAtUtc;
            run.DurationMilliseconds = stopwatch.ElapsedMilliseconds;
            run.ErrorMessage =
                $"Task exceeded the configured timeout of " +
                $"{_executionOptions.TimeoutSeconds} seconds.";

            await _dbContext.SaveChangesAsync(CancellationToken.None);

            _logger.LogWarning(
                "Task {TaskId} timed out.",
                taskId);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            stopwatch.Stop();

            var completedAtUtc = DateTime.UtcNow;

            executionStep.Status = AgentRunStepStatus.Skipped;
            executionStep.CompletedAtUtc = completedAtUtc;
            executionStep.ErrorMessage = "Task was cancelled.";

            developerTask.Status = DomainTaskStatus.Cancelled;
            developerTask.CompletedAtUtc = completedAtUtc;

            run.Status = AgentRunStatus.Cancelled;
            run.CompletedAtUtc = completedAtUtc;
            run.DurationMilliseconds = stopwatch.ElapsedMilliseconds;
            run.ErrorMessage = "Task processing was cancelled.";

            await _dbContext.SaveChangesAsync(CancellationToken.None);

            _logger.LogInformation(
                "Task {TaskId} was cancelled.",
                taskId);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();

            var completedAtUtc = DateTime.UtcNow;

            executionStep.Status = AgentRunStepStatus.Failed;
            executionStep.CompletedAtUtc = completedAtUtc;
            executionStep.ErrorMessage =
                "Task handler failed. Check application logs.";

            developerTask.Status = DomainTaskStatus.Failed;
            developerTask.CompletedAtUtc = completedAtUtc;

            run.Status = AgentRunStatus.Failed;
            run.CompletedAtUtc = completedAtUtc;
            run.DurationMilliseconds = stopwatch.ElapsedMilliseconds;
            run.ErrorMessage =
                "Task processing failed. Check application logs.";

            await _dbContext.SaveChangesAsync(CancellationToken.None);

            _logger.LogError(
                ex,
                "Task {TaskId} failed.",
                taskId);
        }
    }

    private async Task CompleteAsFailedAsync(
        DeveloperTask developerTask,
        AgentRun run,
        Stopwatch stopwatch,
        string errorMessage)
    {
        stopwatch.Stop();

        var now = DateTime.UtcNow;

        _dbContext.AgentRunSteps.AddRange(
            CreateStep(
                run.Id,
                AgentRunStepType.Initialize,
                "Initialize task",
                AgentRunStepStatus.Completed,
                1,
                run.StartedAtUtc,
                now,
                "Task loaded and execution run initialized."),
            CreateStep(
                run.Id,
                AgentRunStepType.ValidateRequest,
                "Validate task support",
                AgentRunStepStatus.Failed,
                2,
                now,
                now,
                null,
                errorMessage));

        developerTask.Status = DomainTaskStatus.Failed;
        developerTask.CompletedAtUtc = now;

        run.Status = AgentRunStatus.Failed;
        run.CompletedAtUtc = now;
        run.DurationMilliseconds = stopwatch.ElapsedMilliseconds;
        run.ErrorMessage = errorMessage;

        await _dbContext.SaveChangesAsync(CancellationToken.None);

        _logger.LogWarning(
            "Task {TaskId} failed validation: {Reason}",
            developerTask.Id,
            errorMessage);
    }

    private static AgentRunStep CreateStep(
        int runId,
        AgentRunStepType stepType,
        string name,
        AgentRunStepStatus status,
        int sequenceNumber,
        DateTime? startedAtUtc,
        DateTime? completedAtUtc,
        string? resultSummary,
        string? errorMessage = null)
    {
        return new AgentRunStep
        {
            AgentRunId = runId,
            StepType = stepType,
            Name = name,
            Status = status,
            SequenceNumber = sequenceNumber,
            StartedAtUtc = startedAtUtc,
            CompletedAtUtc = completedAtUtc,
            ResultSummary = resultSummary,
            ErrorMessage = errorMessage
        };
    }
}