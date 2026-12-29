using System.Collections.Concurrent;
using DevAssistant.Application.Abstractions;

namespace DevAssistant.Infrastructure.Services;

public sealed class TaskCancellationRegistry : ITaskCancellationRegistry
{
    private readonly ConcurrentDictionary<int, CancellationTokenSource> _running = new();

    public bool TryRegister(int taskId, CancellationTokenSource cancellation)
    {
        return _running.TryAdd(taskId, cancellation);
    }

    public bool Cancel(int taskId)
    {
        if (!_running.TryGetValue(taskId, out var cancellation))
            return false;

        try
        {
            cancellation.Cancel();
            return true;
        }
        catch (ObjectDisposedException)
        {
            return false;
        }
    }

    public void Unregister(int taskId)
    {
        _running.TryRemove(taskId, out _);
    }
}