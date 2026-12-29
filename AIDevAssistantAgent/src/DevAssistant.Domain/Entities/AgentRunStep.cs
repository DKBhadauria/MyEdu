
using DevAssistant.Domain.Enums;

namespace DevAssistant.Domain.Entities;

public class AgentRunStep
{
    public int Id { get; set; }

    public int AgentRunId { get; set; }

    public AgentRun AgentRun { get; set; } = null!;

    public AgentRunStepType StepType { get; set; }

    public string Name { get; set; } = string.Empty;

    public AgentRunStepStatus Status { get; set; }

    public int SequenceNumber { get; set; }

    public DateTime? StartedAtUtc { get; set; }

    public DateTime? CompletedAtUtc { get; set; }

    public string? ResultSummary { get; set; }

    public string? ErrorMessage { get; set; }
}
