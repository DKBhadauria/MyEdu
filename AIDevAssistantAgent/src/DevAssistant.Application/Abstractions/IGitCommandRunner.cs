using DevAssistant.Application.Models;

namespace DevAssistant.Application.Abstractions;

/// <summary>
/// Runs the git executable. Arguments are passed as a list rather than a
/// single string so that no value is ever interpreted by a shell.
/// </summary>
public interface IGitCommandRunner
{
    Task<GitCommandResult> RunAsync(
        string workingDirectory,
        IReadOnlyList<string> arguments,
        GitCommandContext? context = null,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Extra process state for one git invocation.
/// </summary>
public sealed class GitCommandContext
{
    /// <summary>
    /// Environment variables set on the child process only. Used to hand
    /// a token to git without putting it on the command line.
    /// </summary>
    public IReadOnlyDictionary<string, string> Environment { get; init; }
        = new Dictionary<string, string>();

    /// <summary>
    /// Values replaced with a placeholder in the command text and in any
    /// captured output.
    /// </summary>
    public IReadOnlyCollection<string> Secrets { get; init; }
        = Array.Empty<string>();
}
