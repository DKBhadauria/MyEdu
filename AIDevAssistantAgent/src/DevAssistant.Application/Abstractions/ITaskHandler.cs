using DevAssistant.Domain.Entities;
using DevAssistant.Domain.Enums;

namespace DevAssistant.Application.Abstractions;

public interface ITaskHandler
{
    TaskType SupportedTaskType { get; }

    Task ExecuteAsync(
        DeveloperTask developerTask,
        CancellationToken cancellationToken);
}