using DevAssistant.Application.Models;

namespace DevAssistant.Application.Abstractions;

/// <summary>
/// Publishes any local folder on this machine to an existing Git remote.
/// </summary>
public interface IGitPublishService
{
    /// <summary>
    /// Reports what a publish would do, without changing anything.
    /// </summary>
    Task<GitWorkspaceStatus> InspectAsync(
        string localPath,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Initialises the folder if needed, commits outstanding changes and
    /// pushes to the remote.
    /// </summary>
    Task<GitPublishResult> PublishAsync(
        GitPublishRequest request,
        CancellationToken cancellationToken = default);
}
