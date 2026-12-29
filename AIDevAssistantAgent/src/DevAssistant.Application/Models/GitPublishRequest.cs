namespace DevAssistant.Application.Models;

/// <summary>
/// Instruction to publish any local folder to an existing Git remote.
/// Nothing here is project specific, so the same request shape works
/// for every project on the machine.
/// </summary>
public sealed class GitPublishRequest
{
    /// <summary>
    /// Folder to publish. Initialised as a Git repository if it is not
    /// one already.
    /// </summary>
    public string LocalPath { get; set; } = string.Empty;

    /// <summary>
    /// HTTPS URL of an existing, empty remote repository.
    /// </summary>
    public string RemoteUrl { get; set; } = string.Empty;

    public string Branch { get; set; } = "main";

    public string CommitMessage { get; set; } = "Initial commit";

    /// <summary>
    /// Optional commit author overrides. When empty the machine's
    /// configured git identity is used.
    /// </summary>
    public string? AuthorName { get; set; }

    public string? AuthorEmail { get; set; }

    /// <summary>
    /// Overwrite remote history with the local branch. Off by default
    /// because it is destructive.
    /// </summary>
    public bool ForcePush { get; set; }
}
