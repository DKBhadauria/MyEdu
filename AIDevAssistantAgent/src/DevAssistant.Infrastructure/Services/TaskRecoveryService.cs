using DevAssistant.Domain.Enums;
using DevAssistant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using DomainTaskStatus = DevAssistant.Domain.Enums.TaskStatus;

namespace DevAssistant.Infrastructure.Services;

public sealed class TaskRecoveryService
{
    private readonly DevAssistantDbContext _dbContext;
    private readonly ILogger<TaskRecoveryService> _logger;

    public TaskRecoveryService(
        DevAssistantDbContext dbContext,
        ILogger<TaskRecoveryService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<IReadOnlyList<int>> RecoverAsync(
        CancellationToken cancellationToken = default)
    {
        var interruptedTasks = await _dbContext.DeveloperTasks
            .Where(x => x.Status == DomainTaskStatus.Running)
            .ToListAsync(cancellationToken);

        var now = DateTime.UtcNow;

        foreach (var task in interruptedTasks)
        {
            task.Status = DomainTaskStatus.Failed;
            task.CompletedAtUtc = now;

            var activeRuns = await _dbContext.AgentRuns
                .Where(x =>
                    x.DeveloperTaskId == task.Id &&
                    x.Status == AgentRunStatus.Running)
                .ToListAsync(cancellationToken);

            foreach (var run in activeRuns)
            {
                run.Status = AgentRunStatus.Failed;
                run.CompletedAtUtc = now;
                run.ErrorMessage =
                    "Application stopped before task execution completed.";

                var activeSteps = await _dbContext.AgentRunSteps
                    .Where(x =>
                        x.AgentRunId == run.Id &&
                        x.Status == AgentRunStepStatus.Running)
                    .ToListAsync(cancellationToken);

                foreach (var step in activeSteps)
                {
                    step.Status = AgentRunStepStatus.Failed;
                    step.CompletedAtUtc = now;
                    step.ErrorMessage =
                        "Application stopped before this step completed.";
                }
            }
        }

        if (interruptedTasks.Count > 0)
        {
            await _dbContext.SaveChangesAsync(cancellationToken);

            _logger.LogWarning(
                "Marked {Count} interrupted task(s) as Failed.",
                interruptedTasks.Count);
        }

        var pendingTasks = await _dbContext.DeveloperTasks
        .Where(x => x.Status == DomainTaskStatus.Pending)
        .ToListAsync(cancellationToken);

        foreach (var task in pendingTasks)
        {
            task.Status = DomainTaskStatus.Queued;
        }

        if (pendingTasks.Count > 0)
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        var queuedTaskIds = await _dbContext.DeveloperTasks
            .AsNoTracking()
            .Where(x => x.Status == DomainTaskStatus.Queued)
            .OrderBy(x => x.CreatedAtUtc)
            .Select(x => x.Id)
            .ToListAsync(cancellationToken);

        _logger.LogInformation(
            "Found {Count} queued task(s) to recover.",
            queuedTaskIds.Count);

        return queuedTaskIds;
    }
}