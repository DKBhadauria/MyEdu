using DevAssistant.Application.Abstractions;
using DevAssistant.Application.Models;
using DevAssistant.Infrastructure.Git;

namespace DevAssistant.UnitTests.Git;

/// <summary>
/// Stands in for the real git process. Records every invocation and
/// returns scripted results, applying the same redaction the real runner
/// does so that secret-leak assertions stay meaningful.
/// </summary>
internal sealed class FakeGitCommandRunner : IGitCommandRunner
{
    private readonly Func<IReadOnlyList<string>, GitCommandResult> _handler;

    public FakeGitCommandRunner(
        Func<IReadOnlyList<string>, GitCommandResult> handler)
    {
        _handler = handler;
    }

    public List<IReadOnlyList<string>> Calls { get; } = [];

    public Task<GitCommandResult> RunAsync(
        string workingDirectory,
        IReadOnlyList<string> arguments,
        GitCommandContext? context = null,
        CancellationToken cancellationToken = default)
    {
        Calls.Add(arguments);

        var result = _handler(arguments);

        return Task.FromResult(new GitCommandResult
        {
            RedactedCommand = GitSecretRedactor.Redact(
                "git " + string.Join(' ', arguments),
                context?.Secrets),
            ExitCode = result.ExitCode,
            StandardOutput = GitSecretRedactor.Redact(
                result.StandardOutput,
                context?.Secrets),
            StandardError = GitSecretRedactor.Redact(
                result.StandardError,
                context?.Secrets)
        });
    }

    /// <summary>
    /// True when any recorded call contained the given argument sequence.
    /// </summary>
    public bool Ran(params string[] sequence)
    {
        return Calls.Any(call => Contains(call, sequence));
    }

    public IReadOnlyList<string>? FindCall(params string[] sequence)
    {
        return Calls.FirstOrDefault(call => Contains(call, sequence));
    }

    private static bool Contains(
        IReadOnlyList<string> call,
        IReadOnlyList<string> sequence)
    {
        for (var start = 0; start + sequence.Count <= call.Count; start++)
        {
            var matched = true;

            for (var offset = 0; offset < sequence.Count; offset++)
            {
                if (!string.Equals(
                        call[start + offset],
                        sequence[offset],
                        StringComparison.Ordinal))
                {
                    matched = false;
                    break;
                }
            }

            if (matched)
            {
                return true;
            }
        }

        return false;
    }

    public static GitCommandResult Ok(string standardOutput = "")
    {
        return new GitCommandResult
        {
            ExitCode = 0,
            StandardOutput = standardOutput
        };
    }

    public static GitCommandResult Fail(string standardError = "")
    {
        return new GitCommandResult
        {
            ExitCode = 1,
            StandardError = standardError
        };
    }
}

/// <summary>
/// Credential provider returning a fixed value, with no file access.
/// </summary>
internal sealed class StubCredentialProvider : IGitCredentialProvider
{
    private readonly GitCredential? _credential;

    public StubCredentialProvider(GitCredential? credential)
    {
        _credential = credential;
    }

    public Task<GitCredential?> GetForRemoteAsync(
        string remoteUrl,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_credential);
    }

    public Task<GitCredentialFileInfo> DescribeAsync(
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new GitCredentialFileInfo
        {
            FilePath = Path.Combine(
                Path.GetTempPath(),
                "git-credentials.txt"),
            Exists = _credential is not null,
            ConfiguredHosts = _credential is null
                ? []
                : [_credential.Host]
        });
    }
}
