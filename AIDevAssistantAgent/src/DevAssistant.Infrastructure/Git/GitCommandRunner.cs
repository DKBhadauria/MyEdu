using System.Diagnostics;
using DevAssistant.Application.Abstractions;
using DevAssistant.Application.Models;
using DevAssistant.Infrastructure.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DevAssistant.Infrastructure.Git;

/// <summary>
/// Executes git as a child process. Arguments are passed through
/// ArgumentList so no value is ever parsed by a shell, and secrets are
/// handed over through the environment rather than the command line.
/// </summary>
public sealed class GitCommandRunner : IGitCommandRunner
{
    private readonly GitOptions _options;
    private readonly ILogger<GitCommandRunner> _logger;

    public GitCommandRunner(
        IOptions<GitOptions> options,
        ILogger<GitCommandRunner> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public async Task<GitCommandResult> RunAsync(
        string workingDirectory,
        IReadOnlyList<string> arguments,
        GitCommandContext? context = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workingDirectory);

        if (arguments is null || arguments.Count == 0)
        {
            throw new ArgumentException(
                "At least one git argument is required.",
                nameof(arguments));
        }

        var secrets = context?.Secrets ?? Array.Empty<string>();

        var redactedCommand = GitSecretRedactor.Redact(
            "git " + string.Join(' ', arguments.Select(Quote)),
            secrets);

        var startInfo = new ProcessStartInfo
        {
            FileName = _options.GitExecutable,
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true
        };

        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        // Never let git block on an interactive prompt: it would hang the
        // background worker instead of failing with a clear message.
        startInfo.Environment["GIT_TERMINAL_PROMPT"] = "0";
        startInfo.Environment["GCM_INTERACTIVE"] = "never";

        if (context?.Environment is not null)
        {
            foreach (var pair in context.Environment)
            {
                startInfo.Environment[pair.Key] = pair.Value;
            }
        }

        using var process = new Process
        {
            StartInfo = startInfo
        };

        try
        {
            process.Start();
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Unable to start git. Command: {Command}",
                redactedCommand);

            return new GitCommandResult
            {
                RedactedCommand = redactedCommand,
                ExitCode = -1,
                StandardError =
                    "Unable to start git. Confirm that Git is installed " +
                    "and available on PATH."
            };
        }

        // Close stdin so a command that unexpectedly waits for input
        // sees end of file rather than hanging.
        process.StandardInput.Close();

        var standardOutputTask =
            process.StandardOutput.ReadToEndAsync(CancellationToken.None);

        var standardErrorTask =
            process.StandardError.ReadToEndAsync(CancellationToken.None);

        using var timeoutSource = new CancellationTokenSource(
            TimeSpan.FromSeconds(
                Math.Max(1, _options.CommandTimeoutSeconds)));

        using var linkedSource =
            CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken,
                timeoutSource.Token);

        try
        {
            await process.WaitForExitAsync(linkedSource.Token);
        }
        catch (OperationCanceledException)
        {
            TryKill(process, redactedCommand);

            if (timeoutSource.IsCancellationRequested &&
                !cancellationToken.IsCancellationRequested)
            {
                return new GitCommandResult
                {
                    RedactedCommand = redactedCommand,
                    ExitCode = -1,
                    StandardError =
                        "git timed out after " +
                        $"{_options.CommandTimeoutSeconds} seconds."
                };
            }

            throw;
        }

        var standardOutput = GitSecretRedactor.Redact(
            await standardOutputTask,
            secrets);

        var standardError = GitSecretRedactor.Redact(
            await standardErrorTask,
            secrets);

        _logger.LogDebug(
            "git exited with {ExitCode}. Command: {Command}",
            process.ExitCode,
            redactedCommand);

        return new GitCommandResult
        {
            RedactedCommand = redactedCommand,
            ExitCode = process.ExitCode,
            StandardOutput = standardOutput.TrimEnd(),
            StandardError = standardError.TrimEnd()
        };
    }

    private void TryKill(Process process, string redactedCommand)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Unable to stop git process. Command: {Command}",
                redactedCommand);
        }
    }

    private static string Quote(string argument)
    {
        return argument.Contains(' ', StringComparison.Ordinal)
            ? $"\"{argument}\""
            : argument;
    }
}
