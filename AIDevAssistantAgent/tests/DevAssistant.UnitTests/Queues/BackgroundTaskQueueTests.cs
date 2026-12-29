
using DevAssistant.Infrastructure.Queues;

namespace DevAssistant.UnitTests.Queues;

public class BackgroundTaskQueueTests
{
    [Fact]
    public async Task EnqueueAndDequeue_ShouldReturnSameTaskId()
    {
        var queue = new BackgroundTaskQueue();

        await queue.EnqueueAsync(101);

        var taskId = await queue.DequeueAsync();

        Assert.Equal(101, taskId);
    }

    [Fact]
    public async Task Dequeue_ShouldPreserveFifoOrder()
    {
        var queue = new BackgroundTaskQueue();

        await queue.EnqueueAsync(101);
        await queue.EnqueueAsync(102);
        await queue.EnqueueAsync(103);

        Assert.Equal(101, await queue.DequeueAsync());
        Assert.Equal(102, await queue.DequeueAsync());
        Assert.Equal(103, await queue.DequeueAsync());
    }

    [Fact]
    public async Task Enqueue_WhenQueueIsFull_ShouldWaitUntilCapacityIsAvailable()
    {
        var queue = new BackgroundTaskQueue(capacity: 1);

        await queue.EnqueueAsync(101);

        var secondEnqueue = queue.EnqueueAsync(102);

        // The queue is full, so the second write should be waiting.
        Assert.False(secondEnqueue.IsCompleted);

        // Reading the first item frees one queue position.
        Assert.Equal(101, await queue.DequeueAsync());

        // The waiting write can now complete.
        await secondEnqueue;

        Assert.Equal(102, await queue.DequeueAsync());
    }

    [Fact]
    public async Task Enqueue_WhenQueueIsFullAndCancelled_ShouldThrow()
    {
        var queue = new BackgroundTaskQueue(capacity: 1);

        await queue.EnqueueAsync(101);

        using var cancellationTokenSource =
            new CancellationTokenSource();

        var secondEnqueue = queue.EnqueueAsync(
            102,
            cancellationTokenSource.Token);

        cancellationTokenSource.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await secondEnqueue);

        // The original queued item must still be available.
        Assert.Equal(101, await queue.DequeueAsync());
    }

    [Fact]
    public async Task Dequeue_WhenCancelled_ShouldThrow()
    {
        var queue = new BackgroundTaskQueue();

        using var cancellationTokenSource =
            new CancellationTokenSource();

        cancellationTokenSource.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await queue.DequeueAsync(
                cancellationTokenSource.Token));
    }

    [Fact]
    public async Task Enqueue_InvalidTaskId_ShouldThrow()
    {
        var queue = new BackgroundTaskQueue();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => queue.EnqueueAsync(0));

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => queue.EnqueueAsync(-1));
    }

    [Fact]
    public void Constructor_InvalidCapacity_ShouldThrow()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new BackgroundTaskQueue(0));

        Assert.Throws<ArgumentOutOfRangeException>(
            () => new BackgroundTaskQueue(-1));
    }
}
