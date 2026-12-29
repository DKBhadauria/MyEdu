using DevAssistant.Application.Models;

namespace DevAssistant.Application.Abstractions;

public interface ITaskCoordinator
{
    Task<TaskDetailsDto> CreateAsync(
        CreateTaskRequest request,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TaskSummaryDto>> GetAllAsync(
        CancellationToken cancellationToken = default);

    Task<TaskDetailsDto?> GetByIdAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<TaskDetailsDto?> CancelAsync(
        int id,
        CancellationToken cancellationToken = default);
}