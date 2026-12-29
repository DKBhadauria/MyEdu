using DevAssistant.Application.Abstractions;
using DevAssistant.Infrastructure.Services;

namespace DevAssistant.Web.Background;

public sealed class BackgroundTaskWorker : BackgroundService
{
    private readonly ITaskQueue _taskQueue;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ITaskCancellationRegistry _cancellationRegistry;
    private readonly ILogger<BackgroundTaskWorker> _logger;

    public BackgroundTaskWorker(
        ITaskQueue taskQueue,
        IServiceScopeFactory scopeFactory,
        ITaskCancellationRegistry cancellationRegistry,
        ILogger<BackgroundTaskWorker> logger)
    {
        _taskQueue = taskQueue;
        _scopeFactory = scopeFactory;
        _cancellationRegistry = cancellationRegistry;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        _logger.LogInformation("Background task worker started.");

        // Recovery can block when the bounded queue fills.
        // Start it before entering the consumer loop so the consumer
        // can drain the queue while recovery continues.
        var recoveryTask = RequeuePersistedTasksAsync(stoppingToken);

        try
        {
            await ConsumeQueueAsync(stoppingToken);
        }
        finally
        {
            try
            {
                await recoveryTask;
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                // Expected during host shutdown.
            }
        }

        _logger.LogInformation("Background task worker stopped.");
    }

    private async Task RequeuePersistedTasksAsync(
        CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();

            var recoveryService = scope.ServiceProvider
                .GetRequiredService<TaskRecoveryService>();

            var taskIds = await recoveryService.RecoverAsync(stoppingToken);

            foreach (var taskId in taskIds)
            {
                await _taskQueue.EnqueueAsync(taskId, stoppingToken);

                _logger.LogInformation(
                    "Recovered queued task {TaskId}.",
                    taskId);
            }
        }
        catch (OperationCanceledException)
            when (stoppingToken.IsCancellationRequested)
        {
            // Expected during shutdown.
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Task recovery failed.");
        }
    }

    private async Task ConsumeQueueAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            int taskId;

            try
            {
                taskId = await _taskQueue.DequeueAsync(stoppingToken);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }

            using var taskCancellation = new CancellationTokenSource();

            if (!_cancellationRegistry.TryRegister(taskId, taskCancellation))
            {
                _logger.LogWarning(
                    "Task {TaskId} is already registered for execution.",
                    taskId);

                continue;
            }

            try
            {
                await using var scope = _scopeFactory.CreateAsyncScope();

                var processor = scope.ServiceProvider
                    .GetRequiredService<IBackgroundTaskProcessor>();

                _logger.LogInformation(
                    "Processing task {TaskId}.",
                    taskId);

                await processor.ProcessAsync(
                    taskId,
                    taskCancellation.Token);
            }
            catch (OperationCanceledException)
                when (taskCancellation.IsCancellationRequested)
            {
                _logger.LogInformation(
                    "Cancellation observed for task {TaskId}.",
                    taskId);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Unexpected error processing task {TaskId}.",
                    taskId);
            }
            finally
            {
                _cancellationRegistry.Unregister(taskId);
            }
        }
    }
}