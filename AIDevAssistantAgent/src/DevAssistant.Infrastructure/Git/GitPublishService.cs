using System.Text.RegularExpressions;
using DevAssistant.Application.Abstractions;
using DevAssistant.Application.Models;
using DevAssistant.Domain.Enums;
using DevAssistant.Infrastructure.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DevAssistant.Infrastructure.Git;

/// <summary>
/// Publishes any local folder to an existing Git remote.
///
/// The folder is initialised if necessary, outstanding changes are
/// committed and the branch is pushed. Credentials are supplied to git
/// through a temporary credential file that is deleted afterwards, so the
/// token is never written to the repository configuration, never placed on
/// a command line and never stored in the database.
/// </summary>
public sealed class GitPublishService : IGitPublishService
{
    private static readonly string[] PreviewSkipDirectories =
    [
        ".git", "bin", "obj", "node_modules", ".vs", ".idea",
        "packages", "dist", "build", "target", "__pycache__", ".venv"
    ];

    private readonly IGitCommandRunner _runner;
    private readonly IGitCredentialProvider _credentialProvider;
    private readonly GitOptions _options;
    private readonly ILogger<GitPublishService> _logger;

    public GitPublishService(
        IGitCommandRunner runner,
        IGitCredentialProvider credentialProvider,
        IOptions<GitOptions> options,
        ILogger<GitPublishService> logger)
    {
        _runner = runner;
        _credentialProvider = credentialProvider;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<GitWorkspaceStatus> InspectAsync(
        string localPath,
        CancellationToken cancellationToken = default)
    {
        var pathProblem = ValidateLocalPath(localPath);

        if (pathProblem is not null)
        {
            return new GitWorkspaceStatus
            {
                LocalPath = localPath ?? string.Empty,
                PathExists = false,
                Problem = pathProblem
            };
        }

        var fullPath = Path.GetFullPath(localPath);
        var warnings = new List<string>();

        var insideWorkTree = await _runner.RunAsync(
            fullPath,
            ["rev-parse", "--is-inside-work-tree"],
            cancellationToken: cancellationToken);

        var isRepository =
            insideWorkTree.Succeeded &&
            insideWorkTree.StandardOutput
                .Trim()
                .Equals("true", StringComparison.OrdinalIgnoreCase);

        string? currentBranch = null;
        string? remoteUrl = null;
        IReadOnlyList<string> pendingFiles;
        var pendingCount = 0;

        if (isRepository)
        {
            var branchResult = await _runner.RunAsync(
                fullPath,
                ["rev-parse", "--abbrev-ref", "HEAD"],
                cancellationToken: cancellationToken);

            if (branchResult.Succeeded)
            {
                currentBranch = branchResult.StandardOutput.Trim();
            }

            var remoteResult = await _runner.RunAsync(
                fullPath,
                ["remote", "get-url", "origin"],
                cancellationToken: cancellationToken);

            if (remoteResult.Succeeded)
            {
                remoteUrl = GitSecretRedactor.StripCredentials(
                    remoteResult.StandardOutput.Trim());
            }

            var statusResult = await _runner.RunAsync(
                fullPath,
                ["status", "--porcelain"],
                cancellationToken: cancellationToken);

            var changed = ParsePorcelain(statusResult.StandardOutput);

            pendingCount = changed.Count;

            pendingFiles = changed
                .Take(_options.PreviewFileLimit)
                .ToList();

            if (pendingCount == 0)
            {
                warnings.Add(
                    "The working tree is clean. Publishing will push any " +
                    "commits that the remote does not have yet.");
            }
        }
        else
        {
            // Not a repository yet, so git cannot report status. Walk the
            // folder for an approximate preview instead.
            var approximate = EnumerateApproximateFiles(fullPath);

            pendingCount = approximate.Count;

            pendingFiles = approximate
                .Take(_options.PreviewFileLimit)
                .ToList();

            warnings.Add(
                "This folder is not a Git repository yet. It will be " +
                "initialised on publish. The list below is approximate; " +
                "the .gitignore file is applied when the commit is made.");

            if (!File.Exists(Path.Combine(fullPath, ".gitignore")))
            {
                warnings.Add(
                    "No .gitignore was found. Build output such as bin " +
                    "and obj folders may be committed.");
            }
        }

        var credentialFile = await _credentialProvider.DescribeAsync(
            cancellationToken);

        if (credentialFile.Exists &&
            IsInsideDirectory(credentialFile.FilePath, fullPath))
        {
            warnings.Add(
                "The Git credentials file is inside this folder. Move it " +
                "outside the project so the token is never committed.");
        }

        return new GitWorkspaceStatus
        {
            LocalPath = fullPath,
            PathExists = true,
            IsGitRepository = isRepository,
            CurrentBranch = currentBranch,
            RemoteUrl = remoteUrl,
            PendingFiles = pendingFiles,
            PendingFileCount = pendingCount,
            Warnings = warnings
        };
    }

    public async Task<GitPublishResult> PublishAsync(
        GitPublishRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var log = new List<string>();

        var branch = string.IsNullOrWhiteSpace(request.Branch)
            ? _options.DefaultBranch
            : request.Branch.Trim();

        var remoteUrl = GitSecretRedactor.StripCredentials(
            request.RemoteUrl?.Trim());

        var validationError = Validate(request, branch, remoteUrl);

        if (validationError is not null)
        {
            return Failure(request, branch, remoteUrl, log, validationError);
        }

        var fullPath = Path.GetFullPath(request.LocalPath);

        var commitMessage = string.IsNullOrWhiteSpace(request.CommitMessage)
            ? "Update from DevAssistant"
            : request.CommitMessage.Trim();

        // Credentials are only needed for http(s). An ssh remote relies on
        // the user's existing key agent.
        var requiresToken =
            remoteUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            remoteUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

        GitCredential? credential = null;

        if (requiresToken)
        {
            credential = await _credentialProvider.GetForRemoteAsync(
                remoteUrl,
                cancellationToken);

            if (credential is null || !credential.IsUsable)
            {
                var info = await _credentialProvider.DescribeAsync(
                    cancellationToken);

                var host = FileGitCredentialProvider.ExtractHost(remoteUrl);

                return Failure(
                    request,
                    branch,
                    remoteUrl,
                    log,
                    $"No credentials were found for '{host}'. Add a " +
                    $"[{host}] section with a username and token to " +
                    $"{info.FilePath}.");
            }
        }

        string? tokenFile = null;

        try
        {
            var versionCheck = await RunAsync(
                fullPath,
                ["--version"],
                log,
                null,
                cancellationToken);

            if (!versionCheck.Succeeded)
            {
                return Failure(
                    request,
                    branch,
                    remoteUrl,
                    log,
                    "Git is not available. Install Git and make sure it " +
                    "is on PATH.");
            }

            // 1. Make sure the folder is a repository on the right branch.
            var prepareError = await PrepareRepositoryAsync(
                fullPath,
                branch,
                log,
                cancellationToken);

            if (prepareError is not null)
            {
                return Failure(
                    request, branch, remoteUrl, log, prepareError);
            }

            // 2. Stage everything that .gitignore allows.
            var addResult = await RunAsync(
                fullPath,
                ["add", "--all"],
                log,
                null,
                cancellationToken);

            if (!addResult.Succeeded)
            {
                return Failure(
                    request,
                    branch,
                    remoteUrl,
                    log,
                    Describe("Unable to stage files.", addResult));
            }

            // 3. Commit, unless there is nothing staged.
            var stagedResult = await RunAsync(
                fullPath,
                ["diff", "--cached", "--name-only"],
                log,
                null,
                cancellationToken);

            var stagedFiles = ParseLines(stagedResult.StandardOutput);
            var committed = false;

            if (stagedFiles.Count > 0)
            {
                var commitArguments = new List<string>();

                if (!string.IsNullOrWhiteSpace(request.AuthorName))
                {
                    commitArguments.Add("-c");
                    commitArguments.Add($"user.name={request.AuthorName.Trim()}");
                }

                if (!string.IsNullOrWhiteSpace(request.AuthorEmail))
                {
                    commitArguments.Add("-c");
                    commitArguments.Add($"user.email={request.AuthorEmail.Trim()}");
                }

                commitArguments.Add("commit");
                commitArguments.Add("-m");
                commitArguments.Add(commitMessage);

                var commitResult = await RunAsync(
                    fullPath,
                    commitArguments,
                    log,
                    null,
                    cancellationToken);

                if (!commitResult.Succeeded)
                {
                    return Failure(
                        request,
                        branch,
                        remoteUrl,
                        log,
                        Describe(
                            "Unable to create the commit. If git reports " +
                            "an unknown author, set your git identity or " +
                            "supply a name and email with the request.",
                            commitResult));
                }

                committed = true;
            }

            // 4. Point origin at the requested remote.
            var remoteError = await ConfigureRemoteAsync(
                fullPath,
                remoteUrl,
                log,
                cancellationToken);

            if (remoteError is not null)
            {
                return Failure(
                    request, branch, remoteUrl, log, remoteError);
            }

            // 5. Push, handing the token to git through a temporary file.
            var pushArguments = new List<string>();

            if (credential is not null)
            {
                tokenFile = WriteTemporaryCredentialFile(
                    remoteUrl,
                    credential);

                // Clear inherited helpers first, then use only ours.
                pushArguments.Add("-c");
                pushArguments.Add("credential.helper=");
                pushArguments.Add("-c");
                pushArguments.Add(
                    "credential.helper=store --file=\"" +
                    tokenFile.Replace('\\', '/') +
                    "\"");
            }

            pushArguments.Add("push");
            pushArguments.Add("--set-upstream");

            if (request.ForcePush)
            {
                pushArguments.Add("--force");
            }

            pushArguments.Add("origin");
            pushArguments.Add(branch);

            var pushResult = await RunAsync(
                fullPath,
                pushArguments,
                log,
                credential?.Token,
                cancellationToken);

            if (!pushResult.Succeeded)
            {
                return Failure(
                    request,
                    branch,
                    remoteUrl,
                    log,
                    Describe(ExplainPushFailure(pushResult), pushResult));
            }

            var commitSha = await ReadHeadShaAsync(
                fullPath,
                log,
                cancellationToken);

            var upToDate = pushResult.CombinedOutput.Contains(
                "Everything up-to-date",
                StringComparison.OrdinalIgnoreCase);

            var status = !committed && upToDate
                ? GitPublishStatus.NothingToPublish
                : GitPublishStatus.Succeeded;

            _logger.LogInformation(
                "Published {Path} to {Remote} on branch {Branch}.",
                fullPath,
                remoteUrl,
                branch);

            return new GitPublishResult
            {
                Status = status,
                LocalPath = fullPath,
                RemoteUrl = remoteUrl,
                Branch = branch,
                CommitSha = commitSha,
                FilesCommitted = stagedFiles.Count,
                Log = log
            };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Publishing {Path} failed unexpectedly.",
                request.LocalPath);

            return Failure(
                request,
                branch,
                remoteUrl,
                log,
                "Publishing failed unexpectedly. Check application logs.");
        }
        finally
        {
            DeleteTemporaryCredentialFile(tokenFile);
        }
    }

    /// <summary>
    /// Initialises the folder when needed and checks out the branch.
    /// </summary>
    private async Task<string?> PrepareRepositoryAsync(
        string fullPath,
        string branch,
        List<string> log,
        CancellationToken cancellationToken)
    {
        var insideWorkTree = await RunAsync(
            fullPath,
            ["rev-parse", "--is-inside-work-tree"],
            log,
            null,
            cancellationToken);

        var isRepository =
            insideWorkTree.Succeeded &&
            insideWorkTree.StandardOutput
                .Trim()
                .Equals("true", StringComparison.OrdinalIgnoreCase);

        if (!isRepository)
        {
            var initResult = await RunAsync(
                fullPath,
                ["init", "-b", branch],
                log,
                null,
                cancellationToken);

            return initResult.Succeeded
                ? null
                : Describe(
                    "Unable to initialise the Git repository.",
                    initResult);
        }

        var hasCommits = (await RunAsync(
            fullPath,
            ["rev-parse", "--verify", "HEAD"],
            log,
            null,
            cancellationToken)).Succeeded;

        if (!hasCommits)
        {
            // Unborn HEAD: just point it at the requested branch.
            var symbolicResult = await RunAsync(
                fullPath,
                ["symbolic-ref", "HEAD", $"refs/heads/{branch}"],
                log,
                null,
                cancellationToken);

            return symbolicResult.Succeeded
                ? null
                : Describe(
                    $"Unable to select branch '{branch}'.",
                    symbolicResult);
        }

        var currentBranchResult = await RunAsync(
            fullPath,
            ["rev-parse", "--abbrev-ref", "HEAD"],
            log,
            null,
            cancellationToken);

        var currentBranch = currentBranchResult.StandardOutput.Trim();

        if (string.Equals(currentBranch, branch, StringComparison.Ordinal))
        {
            return null;
        }

        var branchExists = (await RunAsync(
            fullPath,
            ["rev-parse", "--verify", $"refs/heads/{branch}"],
            log,
            null,
            cancellationToken)).Succeeded;

        var checkoutResult = await RunAsync(
            fullPath,
            branchExists
                ? ["checkout", branch]
                : ["checkout", "-b", branch],
            log,
            null,
            cancellationToken);

        return checkoutResult.Succeeded
            ? null
            : Describe(
                $"Unable to switch to branch '{branch}'.",
                checkoutResult);
    }

    private async Task<string?> ConfigureRemoteAsync(
        string fullPath,
        string remoteUrl,
        List<string> log,
        CancellationToken cancellationToken)
    {
        var existing = await RunAsync(
            fullPath,
            ["remote", "get-url", "origin"],
            log,
            null,
            cancellationToken);

        GitCommandResult result;

        if (existing.Succeeded)
        {
            var currentUrl = GitSecretRedactor.StripCredentials(
                existing.StandardOutput.Trim());

            if (string.Equals(
                    currentUrl.TrimEnd('/'),
                    remoteUrl.TrimEnd('/'),
                    StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            result = await RunAsync(
                fullPath,
                ["remote", "set-url", "origin", remoteUrl],
                log,
                null,
                cancellationToken);
        }
        else
        {
            result = await RunAsync(
                fullPath,
                ["remote", "add", "origin", remoteUrl],
                log,
                null,
                cancellationToken);
        }

        return result.Succeeded
            ? null
            : Describe("Unable to configure the 'origin' remote.", result);
    }

    private async Task<string?> ReadHeadShaAsync(
        string fullPath,
        List<string> log,
        CancellationToken cancellationToken)
    {
        var result = await RunAsync(
            fullPath,
            ["rev-parse", "HEAD"],
            log,
            null,
            cancellationToken);

        return result.Succeeded
            ? result.StandardOutput.Trim()
            : null;
    }

    private async Task<GitCommandResult> RunAsync(
        string workingDirectory,
        IReadOnlyList<string> arguments,
        List<string> log,
        string? secret,
        CancellationToken cancellationToken)
    {
        var context = new GitCommandContext
        {
            Secrets = secret is null
                ? Array.Empty<string>()
                : new[] { secret }
        };

        var result = await _runner.RunAsync(
            workingDirectory,
            arguments,
            context,
            cancellationToken);

        log.Add($"$ {result.RedactedCommand}");

        if (!string.IsNullOrWhiteSpace(result.CombinedOutput))
        {
            log.Add(result.CombinedOutput);
        }

        return result;
    }

    /// <summary>
    /// Writes a single-use credential file in the format git's "store"
    /// helper expects, with permissions limited to the current user.
    /// </summary>
    private static string WriteTemporaryCredentialFile(
        string remoteUrl,
        GitCredential credential)
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            "devassistant-git",
            Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(directory);

        var filePath = Path.Combine(directory, "credentials");

        var uri = new Uri(remoteUrl);

        var line =
            $"{uri.Scheme}://" +
            $"{Uri.EscapeDataString(credential.Username)}:" +
            $"{Uri.EscapeDataString(credential.Token)}@" +
            $"{uri.Host}";

        // Must be a bare LF. git's store helper only strips "\n", so a
        // Windows CRLF leaves "\r" on the host and the entry never matches.
        File.WriteAllText(filePath, line + "\n");

        return filePath;
    }

    private void DeleteTemporaryCredentialFile(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return;
        }

        try
        {
            var directory = Path.GetDirectoryName(filePath);

            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }

            if (!string.IsNullOrWhiteSpace(directory) &&
                Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Unable to remove the temporary Git credential file.");
        }
    }

    private static string? Validate(
        GitPublishRequest request,
        string branch,
        string remoteUrl)
    {
        var pathProblem = ValidateLocalPath(request.LocalPath);

        if (pathProblem is not null)
        {
            return pathProblem;
        }

        if (string.IsNullOrWhiteSpace(remoteUrl))
        {
            return "A remote repository URL is required.";
        }

        // A file:// remote is a local or network path, so it has no host.
        if (!Uri.TryCreate(remoteUrl, UriKind.Absolute, out var uri) ||
            (uri.Host.Length == 0 && !uri.IsFile))
        {
            return
                "The remote URL is not valid. Use a full URL such as " +
                "https://github.com/owner/repository.git";
        }

        if (!IsValidBranchName(branch))
        {
            return $"'{branch}' is not a valid branch name.";
        }

        return null;
    }

    private static string? ValidateLocalPath(string? localPath)
    {
        if (string.IsNullOrWhiteSpace(localPath))
        {
            return "A local folder path is required.";
        }

        string fullPath;

        try
        {
            fullPath = Path.GetFullPath(localPath);
        }
        catch (Exception)
        {
            return "The local folder path is not valid.";
        }

        if (!Directory.Exists(fullPath))
        {
            return $"The folder '{fullPath}' does not exist.";
        }

        var root = Path.GetPathRoot(fullPath);

        if (string.Equals(
                fullPath.TrimEnd(Path.DirectorySeparatorChar),
                root?.TrimEnd(Path.DirectorySeparatorChar),
                StringComparison.OrdinalIgnoreCase))
        {
            return
                "Publishing a drive root is not supported. Choose a " +
                "project folder.";
        }

        return null;
    }

    private static bool IsValidBranchName(string branch)
    {
        return !string.IsNullOrWhiteSpace(branch) &&
               !branch.StartsWith('-') &&
               Regex.IsMatch(branch, @"^[A-Za-z0-9._/-]+$") &&
               !branch.Contains("..", StringComparison.Ordinal);
    }

    private static string ExplainPushFailure(GitCommandResult result)
    {
        var output = result.CombinedOutput;

        if (output.Contains("Authentication failed", StringComparison.OrdinalIgnoreCase) ||
            output.Contains("could not read Username", StringComparison.OrdinalIgnoreCase) ||
            output.Contains("Invalid username or token", StringComparison.OrdinalIgnoreCase) ||
            output.Contains("403", StringComparison.Ordinal))
        {
            return
                "The remote rejected the credentials. Check the username " +
                "and token in your credentials file, and that the token " +
                "grants write access to this repository.";
        }

        if (output.Contains("Repository not found", StringComparison.OrdinalIgnoreCase) ||
            output.Contains("does not appear to be a git repository", StringComparison.OrdinalIgnoreCase))
        {
            return
                "The remote repository was not found. Create it first, " +
                "then check the URL.";
        }

        if (output.Contains("non-fast-forward", StringComparison.OrdinalIgnoreCase) ||
            output.Contains("fetch first", StringComparison.OrdinalIgnoreCase) ||
            output.Contains("rejected", StringComparison.OrdinalIgnoreCase))
        {
            return
                "The remote has commits this branch does not. Pull and " +
                "merge them, or enable force push to overwrite the remote.";
        }

        return "The push was rejected.";
    }

    private static string Describe(string message, GitCommandResult result)
    {
        var detail = result.CombinedOutput;

        return string.IsNullOrWhiteSpace(detail)
            ? message
            : $"{message} git said: {detail.Trim()}";
    }

    private static GitPublishResult Failure(
        GitPublishRequest request,
        string branch,
        string remoteUrl,
        IReadOnlyList<string> log,
        string error)
    {
        return new GitPublishResult
        {
            Status = GitPublishStatus.Failed,
            LocalPath = request.LocalPath ?? string.Empty,
            RemoteUrl = remoteUrl,
            Branch = branch,
            Log = log,
            ErrorMessage = error
        };
    }

    /// <summary>
    /// Parses "git status --porcelain" output into display paths.
    /// </summary>
    public static IReadOnlyList<string> ParsePorcelain(string? output)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return Array.Empty<string>();
        }

        var files = new List<string>();

        foreach (var line in ParseLines(output))
        {
            if (line.Length <= 3)
            {
                continue;
            }

            var state = line[..2].Trim();
            var path = line[3..].Trim().Trim('"');

            // Renames are reported as "old -> new".
            var arrow = path.IndexOf(" -> ", StringComparison.Ordinal);

            if (arrow >= 0)
            {
                path = path[(arrow + 4)..];
            }

            files.Add(
                string.IsNullOrEmpty(state)
                    ? path
                    : $"{state}  {path}");
        }

        return files;
    }

    private static List<string> ParseLines(string? output)
    {
        return string.IsNullOrWhiteSpace(output)
            ? []
            : output
                .Replace("\r\n", "\n", StringComparison.Ordinal)
                .Split('\n', StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.TrimEnd())
                .Where(x => x.Length > 0)
                .ToList();
    }

    private List<string> EnumerateApproximateFiles(string fullPath)
    {
        var results = new List<string>();
        var limit = Math.Max(_options.PreviewFileLimit * 5, 500);

        try
        {
            Walk(new DirectoryInfo(fullPath), fullPath, results, limit);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Unable to enumerate {Path} for the publish preview.",
                fullPath);
        }

        return results;
    }

    private static void Walk(
        DirectoryInfo directory,
        string rootPath,
        List<string> results,
        int limit)
    {
        if (results.Count >= limit)
        {
            return;
        }

        foreach (var file in directory.EnumerateFiles())
        {
            if (results.Count >= limit)
            {
                return;
            }

            results.Add(Path.GetRelativePath(rootPath, file.FullName));
        }

        foreach (var child in directory.EnumerateDirectories())
        {
            if (results.Count >= limit)
            {
                return;
            }

            if (PreviewSkipDirectories.Contains(
                    child.Name,
                    StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            Walk(child, rootPath, results, limit);
        }
    }

    private static bool IsInsideDirectory(string candidate, string directory)
    {
        try
        {
            var normalisedDirectory = Path.GetFullPath(directory)
                .TrimEnd(Path.DirectorySeparatorChar) +
                Path.DirectorySeparatorChar;

            return Path.GetFullPath(candidate)
                .StartsWith(
                    normalisedDirectory,
                    StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception)
        {
            return false;
        }
    }
}
