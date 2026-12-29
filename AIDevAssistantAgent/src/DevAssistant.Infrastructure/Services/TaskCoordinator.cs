using DevAssistant.Application.Abstractions;
using DevAssistant.Application.Models;
using DevAssistant.Domain.Entities;
using DevAssistant.Domain.Enums;
using DevAssistant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

using DomainTaskStatus = DevAssistant.Domain.Enums.TaskStatus;

namespace DevAssistant.Infrastructure.Services;

public sealed class TaskCoordinator : ITaskCoordinator
{
    private readonly DevAssistantDbContext _dbContext;
    private readonly ITaskQueue _taskQueue;
    private readonly ITaskCancellationRegistry _cancellationRegistry;

    public TaskCoordinator(
        DevAssistantDbContext dbContext,
        ITaskQueue taskQueue,
        ITaskCancellationRegistry cancellationRegistry)
    {
        _dbContext = dbContext;
        _taskQueue = taskQueue;
        _cancellationRegistry = cancellationRegistry;
    }

    public async Task<TaskDetailsDto> CreateAsync(
        CreateTaskRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var title = request.Title?.Trim();

        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("Task title is required.");

        if (title.Length > 200)
            throw new ArgumentException("Task title cannot exceed 200 characters.");

        if (request.Description?.Length > 4000)
            throw new ArgumentException("Description cannot exceed 4000 characters.");

        if (request.RequestedScope?.Length > 2000)
            throw new ArgumentException("Requested scope cannot exceed 2000 characters.");

        if (!Enum.IsDefined(request.TaskType))
            throw new ArgumentException("Invalid task type.");

        if (request.RepositoryId.HasValue)
        {
            var repositoryExists = await _dbContext.Repositories
                .AnyAsync(
                    x => x.Id == request.RepositoryId.Value,
                    cancellationToken);

            if (!repositoryExists)
                throw new ArgumentException("The selected repository does not exist.");
        }

        var now = DateTime.UtcNow;

        var developerTask = new DeveloperTask
        {
            RepositoryId = request.RepositoryId,
            TaskType = request.TaskType,
            Title = title,
            Description = request.Description?.Trim(),
            RequestedScope = request.RequestedScope?.Trim(),
            Status = DomainTaskStatus.Pending,
            CreatedAtUtc = now
        };

        _dbContext.DeveloperTasks.Add(developerTask);

        // First persist the task before it can enter the queue.
        await _dbContext.SaveChangesAsync(cancellationToken);

        developerTask.Status = DomainTaskStatus.Queued;

        await _dbContext.SaveChangesAsync(cancellationToken);

        try
        {
            // Do not use the HTTP request cancellation token here.
            // Once persisted, the task must still be dispatched even if
            // the client disconnects.
            await _taskQueue.EnqueueAsync(
                developerTask.Id,
                CancellationToken.None);
        }
        catch
        {
            developerTask.Status = DomainTaskStatus.Failed;
            developerTask.CompletedAtUtc = DateTime.UtcNow;

            await _dbContext.SaveChangesAsync(CancellationToken.None);
            throw;
        }

        return MapDetails(developerTask, []);
    }

    public async Task<IReadOnlyList<TaskSummaryDto>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.DeveloperTasks
            .AsNoTracking()
            .OrderByDescending(x => x.CreatedAtUtc)
            .Select(x => new TaskSummaryDto(
                x.Id,
                x.TaskType,
                x.Title,
                x.Status,
                x.CreatedAtUtc,
                x.StartedAtUtc,
                x.CompletedAtUtc))
            .ToListAsync(cancellationToken);
    }

    public async Task<TaskDetailsDto?> GetByIdAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var task = await _dbContext.DeveloperTasks
            .AsNoTracking()
            .Include(x => x.Runs)
                .ThenInclude(x => x.Steps)
            .FirstOrDefaultAsync(
                x => x.Id == id,
                cancellationToken);

        return task is null
            ? null
            : MapDetails(task, task.Runs);
    }

    public async Task<TaskDetailsDto?> CancelAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var task = await _dbContext.DeveloperTasks
            .Include(x => x.Runs)
                .ThenInclude(x => x.Steps)
            .FirstOrDefaultAsync(
                x => x.Id == id,
                cancellationToken);

        if (task is null)
            return null;

        if (IsTerminal(task.Status))
            return MapDetails(task, task.Runs);

        if (task.Status is DomainTaskStatus.Pending or DomainTaskStatus.Queued)
        {
            task.Status = DomainTaskStatus.Cancelled;
            task.CompletedAtUtc = DateTime.UtcNow;

            await _dbContext.SaveChangesAsync(cancellationToken);

            return MapDetails(task, task.Runs);
        }

        if (task.Status == DomainTaskStatus.Running)
        {
            // The processor will persist the Cancelled state when it
            // observes this token.
            _cancellationRegistry.Cancel(task.Id);

            return MapDetails(task, task.Runs);
        }

        return MapDetails(task, task.Runs);
    }

    private static bool IsTerminal(DomainTaskStatus status)
    {
        return status is
            DomainTaskStatus.Completed or
            DomainTaskStatus.Failed or
            DomainTaskStatus.Cancelled or
            DomainTaskStatus.TimedOut;
    }

    private static TaskDetailsDto MapDetails(
        DeveloperTask task,
        IEnumerable<AgentRun> runs)
    {
        var runDtos = runs
            .OrderByDescending(x => x.StartedAtUtc)
            .Select(run => new AgentRunDto(
                run.Id,
                run.ModelName,
                run.Status,
                run.StartedAtUtc,
                run.CompletedAtUtc,
                run.DurationMilliseconds,
                run.ErrorMessage,
                run.Steps
                    .OrderBy(x => x.SequenceNumber)
                    .Select(step => new AgentRunStepDto(
                        step.Id,
                        step.StepType,
                        step.Name,
                        step.Status,
                        step.SequenceNumber,
                        step.StartedAtUtc,
                        step.CompletedAtUtc,
                        step.ResultSummary,
                        step.ErrorMessage))
                    .ToList()))
            .ToList();

        return new TaskDetailsDto(
            task.Id,
            task.RepositoryId,
            task.TaskType,
            task.Title,
            task.Description,
            task.RequestedScope,
            task.Status,
            task.CreatedAtUtc,
            task.StartedAtUtc,
            task.CompletedAtUtc,
            runDtos);
    }
}