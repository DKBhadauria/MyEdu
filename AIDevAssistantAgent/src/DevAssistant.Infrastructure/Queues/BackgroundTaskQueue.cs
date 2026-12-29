
using System.Threading.Channels;
using DevAssistant.Application.Abstractions;

namespace DevAssistant.Infrastructure.Queues;

public sealed class BackgroundTaskQueue : ITaskQueue
{
    private const int DefaultCapacity = 20;

    private readonly Channel<int> _channel;

    public BackgroundTaskQueue(int capacity = DefaultCapacity)
    {
        if (capacity <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(capacity),
                "Queue capacity must be greater than zero.");
        }

        var options = new BoundedChannelOptions(capacity)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
            SingleWriter = false,
            AllowSynchronousContinuations = false
        };

        _channel = Channel.CreateBounded<int>(options);
    }

    public async Task EnqueueAsync(
        int taskId,
        CancellationToken cancellationToken = default)
    {
        if (taskId <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(taskId),
                "Task ID must be greater than zero.");
        }

        await _channel.Writer.WriteAsync(
            taskId,
            cancellationToken);
    }

    public ValueTask<int> DequeueAsync(
        CancellationToken cancellationToken = default)
    {
        return _channel.Reader.ReadAsync(cancellationToken);
    }
}
