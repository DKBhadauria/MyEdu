
namespace DevAssistant.Domain.Enums;

/// <summary>
/// Outcome of a single attempt to publish a local folder to a Git remote.
/// </summary>
public enum GitPublishStatus
{
    Pending = 0,
    Running = 1,
    Succeeded = 2,
    Failed = 3,

    /// <summary>
    /// The working tree had no changes to commit and the remote was
    /// already up to date, so no push was necessary.
    /// </summary>
    NothingToPublish = 4
}
