using DevAssistant.Application.Abstractions;
using DevAssistant.Application.Models;
using DevAssistant.Infrastructure.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DevAssistant.Infrastructure.Git;

/// <summary>
/// Reads Git credentials from a plain text file on this machine.
///
/// Supported layout, one section per host:
///
///   # comments start with # or ;
///   [github.com]
///   username = your-user
///   token    = your-personal-access-token
///
///   [gitlab.com]
///   username = your-user
///   token    = your-token
///
/// A file with no section header is treated as a default entry that
/// applies to any host, as is a section named [default] or [*].
/// </summary>
public sealed class FileGitCredentialProvider : IGitCredentialProvider
{
    private const string DefaultSection = "default";

    private static readonly string[] UsernameKeys =
        ["username", "user", "login"];

    private static readonly string[] TokenKeys =
        ["token", "password", "pat", "accesstoken"];

    private static readonly string[] HostKeys =
        ["host", "hostname", "url"];

    private readonly GitOptions _options;
    private readonly ILogger<FileGitCredentialProvider> _logger;

    public FileGitCredentialProvider(
        IOptions<GitOptions> options,
        ILogger<FileGitCredentialProvider> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    /// <summary>
    /// Absolute path of the credentials file in use.
    /// </summary>
    public string CredentialsFilePath => ResolvePath(_options);

    public async Task<GitCredential?> GetForRemoteAsync(
        string remoteUrl,
        CancellationToken cancellationToken = default)
    {
        var host = ExtractHost(remoteUrl);

        if (string.IsNullOrWhiteSpace(host))
        {
            return null;
        }

        var entries = await ReadEntriesAsync(cancellationToken);

        // Exact host wins over the catch-all entry.
        var match =
            entries.FirstOrDefault(x =>
                string.Equals(
                    x.Host,
                    host,
                    StringComparison.OrdinalIgnoreCase))
            ?? entries.FirstOrDefault(x =>
                x.Host is DefaultSection or "*");

        if (match is null || !match.IsUsable)
        {
            return null;
        }

        return new GitCredential
        {
            Host = host,
            Username = match.Username,
            Token = match.Token
        };
    }

    public async Task<GitCredentialFileInfo> DescribeAsync(
        CancellationToken cancellationToken = default)
    {
        var path = CredentialsFilePath;

        if (!File.Exists(path))
        {
            return new GitCredentialFileInfo
            {
                FilePath = path,
                Exists = false,
                Problem =
                    "No credentials file found. Create this file and add " +
                    "a section for your Git host."
            };
        }

        try
        {
            var entries = await ReadEntriesAsync(cancellationToken);

            var usable = entries
                .Where(x => x.IsUsable)
                .Select(x => x.Host)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            return new GitCredentialFileInfo
            {
                FilePath = path,
                Exists = true,
                ConfiguredHosts = usable,
                Problem = usable.Count == 0
                    ? "The file was read but no entry has both a username " +
                      "and a token."
                    : null
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Unable to read the Git credentials file at {Path}.",
                path);

            return new GitCredentialFileInfo
            {
                FilePath = path,
                Exists = true,
                Problem = "The credentials file could not be read."
            };
        }
    }

    /// <summary>
    /// Resolves the configured path, expanding environment variables and
    /// falling back to the per-user default location.
    /// </summary>
    public static string ResolvePath(GitOptions options)
    {
        var configured = options.CredentialsFilePath;

        if (!string.IsNullOrWhiteSpace(configured))
        {
            return Path.GetFullPath(
                Environment.ExpandEnvironmentVariables(configured.Trim()));
        }

        var profile = Environment.GetFolderPath(
            Environment.SpecialFolder.UserProfile);

        return Path.Combine(
            profile,
            ".devassistant",
            "git-credentials.txt");
    }

    /// <summary>
    /// Host portion of a remote URL, for both https and scp-style ssh.
    /// </summary>
    public static string? ExtractHost(string? remoteUrl)
    {
        if (string.IsNullOrWhiteSpace(remoteUrl))
        {
            return null;
        }

        var trimmed = remoteUrl.Trim();

        if (Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) &&
            !string.IsNullOrEmpty(uri.Host))
        {
            return uri.Host;
        }

        // scp-style: git@github.com:owner/repo.git
        var at = trimmed.IndexOf('@');
        var colon = trimmed.IndexOf(':');

        if (at >= 0 && colon > at)
        {
            return trimmed[(at + 1)..colon];
        }

        return null;
    }

    private async Task<IReadOnlyList<CredentialEntry>> ReadEntriesAsync(
        CancellationToken cancellationToken)
    {
        var path = CredentialsFilePath;

        if (!File.Exists(path))
        {
            return Array.Empty<CredentialEntry>();
        }

        var lines = await File.ReadAllLinesAsync(path, cancellationToken);

        return Parse(lines);
    }

    /// <summary>
    /// Parses the credentials file. Kept static and pure so it can be
    /// unit tested without touching the file system.
    /// </summary>
    public static IReadOnlyList<CredentialEntry> Parse(
        IEnumerable<string> lines)
    {
        var entries = new List<CredentialEntry>();
        var current = new CredentialEntry { Host = DefaultSection };

        foreach (var rawLine in lines)
        {
            var line = rawLine.Trim();

            if (line.Length == 0 ||
                line.StartsWith('#') ||
                line.StartsWith(';'))
            {
                continue;
            }

            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                if (current.HasAnyValue)
                {
                    entries.Add(current);
                }

                var sectionName = line[1..^1].Trim();

                current = new CredentialEntry
                {
                    Host = NormaliseHost(sectionName)
                };

                continue;
            }

            var separator = line.IndexOf('=');

            if (separator <= 0)
            {
                continue;
            }

            var key = line[..separator]
                .Trim()
                .Replace("_", string.Empty, StringComparison.Ordinal)
                .Replace("-", string.Empty, StringComparison.Ordinal)
                .ToLowerInvariant();

            var value = line[(separator + 1)..].Trim().Trim('"');

            if (UsernameKeys.Contains(key))
            {
                current.Username = value;
            }
            else if (TokenKeys.Contains(key))
            {
                current.Token = value;
            }
            else if (HostKeys.Contains(key))
            {
                current.Host = NormaliseHost(value);
            }
        }

        if (current.HasAnyValue)
        {
            entries.Add(current);
        }

        return entries;
    }

    private static string NormaliseHost(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return DefaultSection;
        }

        var host = ExtractHost(value);

        return (host ?? value).Trim().ToLowerInvariant();
    }

    public sealed class CredentialEntry
    {
        public string Host { get; set; } = DefaultSection;

        public string Username { get; set; } = string.Empty;

        public string Token { get; set; } = string.Empty;

        public bool IsUsable =>
            !string.IsNullOrWhiteSpace(Username) &&
            !string.IsNullOrWhiteSpace(Token);

        public bool HasAnyValue =>
            !string.IsNullOrWhiteSpace(Username) ||
            !string.IsNullOrWhiteSpace(Token);
    }
}
