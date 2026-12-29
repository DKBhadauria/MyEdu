using DevAssistant.Domain.Enums;

namespace DevAssistant.Application.Models;

public sealed record TaskSummaryDto(
    int Id,
    TaskType TaskType,
    string Title,
    Domain.Enums.TaskStatus Status,
    DateTime CreatedAtUtc,
    DateTime? StartedAtUtc,
    DateTime? CompletedAtUtc);