namespace DevAssistant.Application.Models;

/// <summary>
/// A username and personal access token read from the local credentials
/// file. Never persisted to the database and never written to logs.
/// </summary>
public sealed class GitCredential
{
    /// <summary>
    /// Host the credential applies to, for example "github.com".
    /// </summary>
    public string Host { get; init; } = string.Empty;

    public string Username { get; init; } = string.Empty;

    public string Token { get; init; } = string.Empty;

    public bool IsUsable =>
        !string.IsNullOrWhiteSpace(Username) &&
        !string.IsNullOrWhiteSpace(Token);
}
