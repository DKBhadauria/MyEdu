using DevAssistant.Domain.Enums;

namespace DevAssistant.Application.Models;

/// <summary>
/// Outcome of a publish attempt, including a redacted command log.
/// </summary>
public sealed class GitPublishResult
{
    public GitPublishStatus Status { get; init; }

    public string LocalPath { get; init; } = string.Empty;

    public string RemoteUrl { get; init; } = string.Empty;

    public string Branch { get; init; } = string.Empty;

    public string? CommitSha { get; init; }

    public int FilesCommitted { get; init; }

    /// <summary>
    /// Redacted transcript of every git command that ran.
    /// </summary>
    public IReadOnlyList<string> Log { get; init; }
        = Array.Empty<string>();

    public string? ErrorMessage { get; init; }

    public bool Succeeded =>
        Status is GitPublishStatus.Succeeded
            or GitPublishStatus.NothingToPublish;
}
