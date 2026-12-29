namespace DevAssistant.Application.Abstractions;

public interface IBackgroundTaskProcessor
{
    Task ProcessAsync(
        int taskId,
        CancellationToken cancellationToken = default);
}