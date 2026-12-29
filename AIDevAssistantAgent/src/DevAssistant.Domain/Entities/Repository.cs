
namespace DevAssistant.Domain.Entities;

public class Repository
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string LocalPath { get; set; } = string.Empty;

    public string? RemoteUrl { get; set; }

    public string? DefaultBranch { get; set; }

    public bool IsTrusted { get; set; }

    public DateTime? LastScannedAtUtc { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }

    public ICollection<DeveloperTask> Tasks { get; set; }
        = new List<DeveloperTask>();
}
