namespace DevAssistant.Application.Models;

/// <summary>
/// Safe description of the credentials file for display in the UI.
/// Deliberately carries no tokens.
/// </summary>
public sealed class GitCredentialFileInfo
{
    public string FilePath { get; init; } = string.Empty;

    public bool Exists { get; init; }

    /// <summary>
    /// Hosts that have a usable entry, for example "github.com".
    /// </summary>
    public IReadOnlyList<string> ConfiguredHosts { get; init; }
        = Array.Empty<string>();

    /// <summary>
    /// Why the file could not be read or parsed, when applicable.
    /// </summary>
    public string? Problem { get; init; }
}
