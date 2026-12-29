namespace DevAssistant.Application.Models;

/// <summary>
/// Read-only snapshot of a local folder, used to preview what a publish
/// would do before anything is changed.
/// </summary>
public sealed class GitWorkspaceStatus
{
    public string LocalPath { get; init; } = string.Empty;

    public bool PathExists { get; init; }

    public bool IsGitRepository { get; init; }

    public string? CurrentBranch { get; init; }

    /// <summary>
    /// Existing "origin" URL, with credentials stripped.
    /// </summary>
    public string? RemoteUrl { get; init; }

    /// <summary>
    /// Paths that would be included in the next commit, after
    /// .gitignore is applied. Capped for display.
    /// </summary>
    public IReadOnlyList<string> PendingFiles { get; init; }
        = Array.Empty<string>();

    public int PendingFileCount { get; init; }

    /// <summary>
    /// Non-fatal things worth showing the user before they publish,
    /// such as a credentials file sitting inside the folder.
    /// </summary>
    public IReadOnlyList<string> Warnings { get; init; }
        = Array.Empty<string>();

    public string? Problem { get; init; }
}
