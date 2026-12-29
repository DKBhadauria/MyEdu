
using DevAssistant.Domain.Enums;

namespace DevAssistant.Domain.Entities;

/// <summary>
/// An audit record of one publish attempt: which folder was pushed,
/// where it went, and what happened. Credentials are never stored here.
/// </summary>
public class GitPublishOperation
{
    public int Id { get; set; }

    public int? DeveloperTaskId { get; set; }

    public DeveloperTask? DeveloperTask { get; set; }

    public int? RepositoryId { get; set; }

    public Repository? Repository { get; set; }

    /// <summary>
    /// Absolute path of the local folder that was published.
    /// </summary>
    public string LocalPath { get; set; } = string.Empty;

    /// <summary>
    /// Remote URL with any embedded credentials removed.
    /// </summary>
    public string RemoteUrl { get; set; } = string.Empty;

    public string Branch { get; set; } = string.Empty;

    public string CommitMessage { get; set; } = string.Empty;

    public string? CommitSha { get; set; }

    public GitPublishStatus Status { get; set; }

    public int FilesCommitted { get; set; }

    /// <summary>
    /// Redacted transcript of the git commands that were run.
    /// </summary>
    public string? Log { get; set; }

    public string? ErrorMessage { get; set; }

    public DateTime StartedAtUtc { get; set; }

    public DateTime? CompletedAtUtc { get; set; }
}
