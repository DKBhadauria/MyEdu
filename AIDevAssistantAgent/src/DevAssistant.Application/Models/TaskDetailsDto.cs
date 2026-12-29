using DevAssistant.Domain.Enums;

namespace DevAssistant.Application.Models;

public sealed record TaskDetailsDto(
    int Id,
    int? RepositoryId,
    TaskType TaskType,
    string Title,
    string? Description,
    string? RequestedScope,
    Domain.Enums.TaskStatus Status,
    DateTime CreatedAtUtc,
    DateTime? StartedAtUtc,
    DateTime? CompletedAtUtc,
    IReadOnlyList<AgentRunDto> Runs);

public sealed record AgentRunDto(
    int Id,
    string ModelName,
    AgentRunStatus Status,
    DateTime StartedAtUtc,
    DateTime? CompletedAtUtc,
    long? DurationMilliseconds,
    string? ErrorMessage,
    IReadOnlyList<AgentRunStepDto> Steps);

public sealed record AgentRunStepDto(
    int Id,
    AgentRunStepType StepType,
    string Name,
    AgentRunStepStatus Status,
    int SequenceNumber,
    DateTime? StartedAtUtc,
    DateTime? CompletedAtUtc,
    string? ResultSummary,
    string? ErrorMessage);