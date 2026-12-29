
namespace DevAssistant.Application.Abstractions;

public interface ITaskQueue
{
    Task EnqueueAsync(
        int taskId,
        CancellationToken cancellationToken = default);

    ValueTask<int> DequeueAsync(
        CancellationToken cancellationToken = default);
}
