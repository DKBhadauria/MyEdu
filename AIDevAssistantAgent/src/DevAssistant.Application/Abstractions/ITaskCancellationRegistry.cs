namespace DevAssistant.Application.Abstractions;

public interface ITaskCancellationRegistry
{
    bool TryRegister(int taskId, CancellationTokenSource cancellation);
    bool Cancel(int taskId);
    void Unregister(int taskId);
}