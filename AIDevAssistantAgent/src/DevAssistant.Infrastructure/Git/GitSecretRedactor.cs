using System.Text.RegularExpressions;

namespace DevAssistant.Infrastructure.Git;

/// <summary>
/// Removes tokens and embedded credentials from text before it reaches a
/// log, the database or the UI.
/// </summary>
public static partial class GitSecretRedactor
{
    public const string Placeholder = "***";

    /// <summary>
    /// Replaces every supplied secret value found in the text.
    /// </summary>
    public static string Redact(
        string? text,
        IEnumerable<string>? secrets)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var result = text;

        if (secrets is not null)
        {
            // Longest first, so that a secret containing another secret
            // is not partially replaced.
            foreach (var secret in secrets
                .Where(x => !string.IsNullOrWhiteSpace(x) && x.Length >= 4)
                .OrderByDescending(x => x.Length))
            {
                result = result.Replace(
                    secret,
                    Placeholder,
                    StringComparison.Ordinal);
            }
        }

        return RedactUrlCredentials(result);
    }

    /// <summary>
    /// Rewrites "https://user:token@host/path" as "https://host/path".
    /// </summary>
    public static string RedactUrlCredentials(string? text)
    {
        return string.IsNullOrEmpty(text)
            ? string.Empty
            : UserInfoPattern().Replace(text, "$1");
    }

    /// <summary>
    /// Returns the URL without any user information component, suitable
    /// for storing and displaying.
    /// </summary>
    public static string StripCredentials(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return string.Empty;
        }

        var trimmed = url.Trim();

        if (Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) &&
            !string.IsNullOrEmpty(uri.UserInfo))
        {
            var builder = new UriBuilder(uri)
            {
                UserName = string.Empty,
                Password = string.Empty
            };

            return builder.Uri.ToString();
        }

        return RedactUrlCredentials(trimmed);
    }

    // Matches the credentials portion of a URL: scheme://  user:pass @
    [GeneratedRegex(
        @"\b([a-zA-Z][a-zA-Z0-9+.\-]*://)[^/\s:@]+(?::[^/\s@]*)?@",
        RegexOptions.Compiled)]
    private static partial Regex UserInfoPattern();
}
