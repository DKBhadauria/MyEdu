using DevAssistant.Application.Models;

namespace DevAssistant.Application.Abstractions;

/// <summary>
/// Supplies Git credentials from local machine storage. Implementations
/// must never transmit credentials anywhere except to the git process.
/// </summary>
public interface IGitCredentialProvider
{
    /// <summary>
    /// Finds the credential matching the host of <paramref name="remoteUrl"/>,
    /// or null when none is configured.
    /// </summary>
    Task<GitCredential?> GetForRemoteAsync(
        string remoteUrl,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Describes the credentials file for display. Returns no tokens.
    /// </summary>
    Task<GitCredentialFileInfo> DescribeAsync(
        CancellationToken cancellationToken = default);
}
