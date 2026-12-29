
using DevAssistant.Domain.Enums;

namespace DevAssistant.Domain.Entities;

public class DeveloperTask
{
    public int Id { get; set; }

    public int? RepositoryId { get; set; }

    public Repository? Repository { get; set; }

    public TaskType TaskType { get; set; }

    public string Title { get; set; } = string.Empty;

    public string? Description { get; set; }

    public string? RequestedScope { get; set; }

    public Enums.TaskStatus Status { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime? StartedAtUtc { get; set; }

    public DateTime? CompletedAtUtc { get; set; }

    public ICollection<AgentRun> Runs { get; set; }
        = new List<AgentRun>();
}
