namespace DevAssistant.Application.Models;

/// <summary>
/// Result of running a single git command. Output is already redacted
/// by the runner, so it is safe to log or display.
/// </summary>
public sealed class GitCommandResult
{
    /// <summary>
    /// The command line that was executed, with secrets replaced.
    /// </summary>
    public string RedactedCommand { get; init; } = string.Empty;

    public int ExitCode { get; init; }

    public string StandardOutput { get; init; } = string.Empty;

    public string StandardError { get; init; } = string.Empty;

    public bool Succeeded => ExitCode == 0;

    /// <summary>
    /// Standard output and standard error joined, for display.
    /// </summary>
    public string CombinedOutput =>
        string.Join(
            Environment.NewLine,
            new[] { StandardOutput, StandardError }
                .Where(x => !string.IsNullOrWhiteSpace(x)));
}
