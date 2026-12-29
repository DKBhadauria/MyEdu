
using DevAssistant.Domain.Enums;

namespace DevAssistant.Domain.Entities;

public class AgentRun
{
    public int Id { get; set; }

    public int DeveloperTaskId { get; set; }

    public DeveloperTask DeveloperTask { get; set; } = null!;

    public string ModelName { get; set; } = string.Empty;

    public string? PromptVersion { get; set; }

    public AgentRunStatus Status { get; set; }

    public DateTime StartedAtUtc { get; set; }

    public DateTime? CompletedAtUtc { get; set; }

    public long? DurationMilliseconds { get; set; }

    public string? ErrorMessage { get; set; }

    public ICollection<AgentRunStep> Steps { get; set; }
        = new List<AgentRunStep>();
}
