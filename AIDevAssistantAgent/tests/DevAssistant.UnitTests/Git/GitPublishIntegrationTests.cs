using System.Diagnostics;
using DevAssistant.Application.Models;
using DevAssistant.Domain.Enums;
using DevAssistant.Infrastructure.Git;
using DevAssistant.Infrastructure.Options;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace DevAssistant.UnitTests.Git;

/// <summary>
/// Drives the real git executable against a throwaway bare repository.
/// This proves the actual command sequence works, which the mocked tests
/// cannot. Skipped automatically when git is not installed.
/// </summary>
public class GitPublishIntegrationTests
{
    [SkippableFact]
    public async Task PublishAsync_ShouldPushANewProjectToABareRemote()
    {
        Skip.IfNot(GitIsAvailable(), "git is not installed.");

        using var workspace = new GitWorkspace();

        File.WriteAllText(
            Path.Combine(workspace.ProjectPath, "Program.cs"),
            "// hello");

        File.WriteAllText(
            Path.Combine(workspace.ProjectPath, ".gitignore"),
            "ignored.txt" + Environment.NewLine);

        File.WriteAllText(
            Path.Combine(workspace.ProjectPath, "ignored.txt"),
            "should not be committed");

        var service = CreateService();

        var result = await service.PublishAsync(new GitPublishRequest
        {
            LocalPath = workspace.ProjectPath,
            RemoteUrl = workspace.RemoteUrl,
            Branch = "main",
            CommitMessage = "Initial commit",
            AuthorName = "DevAssistant Test",
            AuthorEmail = "test@example.invalid"
        });

        Assert.True(
            result.Succeeded,
            $"Publish failed: {result.ErrorMessage}");

        Assert.Equal(GitPublishStatus.Succeeded, result.Status);
        Assert.NotNull(result.CommitSha);

        // The remote must now hold exactly the committed files.
        var tracked = workspace.RunInRemote(
            "ls-tree", "-r", "--name-only", "main");

        Assert.Contains("Program.cs", tracked);
        Assert.Contains(".gitignore", tracked);
        Assert.DoesNotContain("ignored.txt", tracked);
    }

    [SkippableFact]
    public async Task PublishAsync_ShouldPushASecondChange()
    {
        Skip.IfNot(GitIsAvailable(), "git is not installed.");

        using var workspace = new GitWorkspace();

        File.WriteAllText(
            Path.Combine(workspace.ProjectPath, "first.txt"),
            "one");

        var service = CreateService();

        var request = new GitPublishRequest
        {
            LocalPath = workspace.ProjectPath,
            RemoteUrl = workspace.RemoteUrl,
            Branch = "main",
            CommitMessage = "First commit",
            AuthorName = "DevAssistant Test",
            AuthorEmail = "test@example.invalid"
        };

        var first = await service.PublishAsync(request);

        Assert.True(first.Succeeded, first.ErrorMessage);

        File.WriteAllText(
            Path.Combine(workspace.ProjectPath, "second.txt"),
            "two");

        request.CommitMessage = "Second commit";

        var second = await service.PublishAsync(request);

        Assert.True(second.Succeeded, second.ErrorMessage);
        Assert.Equal(GitPublishStatus.Succeeded, second.Status);
        Assert.NotEqual(first.CommitSha, second.CommitSha);

        var tracked = workspace.RunInRemote(
            "ls-tree", "-r", "--name-only", "main");

        Assert.Contains("first.txt", tracked);
        Assert.Contains("second.txt", tracked);
    }

    [SkippableFact]
    public async Task PublishAsync_ShouldReportNothingToPublishOnRepeat()
    {
        Skip.IfNot(GitIsAvailable(), "git is not installed.");

        using var workspace = new GitWorkspace();

        File.WriteAllText(
            Path.Combine(workspace.ProjectPath, "only.txt"),
            "content");

        var service = CreateService();

        var request = new GitPublishRequest
        {
            LocalPath = workspace.ProjectPath,
            RemoteUrl = workspace.RemoteUrl,
            Branch = "main",
            CommitMessage = "Initial commit",
            AuthorName = "DevAssistant Test",
            AuthorEmail = "test@example.invalid"
        };

        var first = await service.PublishAsync(request);

        Assert.True(first.Succeeded, first.ErrorMessage);

        // Nothing changed since the previous publish.
        var second = await service.PublishAsync(request);

        Assert.Equal(GitPublishStatus.NothingToPublish, second.Status);
        Assert.True(second.Succeeded);
    }

    [SkippableFact]
    public async Task InspectAsync_ShouldSeeChangesAfterAPublish()
    {
        Skip.IfNot(GitIsAvailable(), "git is not installed.");

        using var workspace = new GitWorkspace();

        File.WriteAllText(
            Path.Combine(workspace.ProjectPath, "file.txt"),
            "content");

        var service = CreateService();

        var before = await service.InspectAsync(workspace.ProjectPath);

        Assert.False(before.IsGitRepository);

        await service.PublishAsync(new GitPublishRequest
        {
            LocalPath = workspace.ProjectPath,
            RemoteUrl = workspace.RemoteUrl,
            Branch = "main",
            CommitMessage = "Initial commit",
            AuthorName = "DevAssistant Test",
            AuthorEmail = "test@example.invalid"
        });

        File.WriteAllText(
            Path.Combine(workspace.ProjectPath, "file.txt"),
            "changed content");

        var after = await service.InspectAsync(workspace.ProjectPath);

        Assert.True(after.IsGitRepository);
        Assert.Equal("main", after.CurrentBranch);
        Assert.Equal(1, after.PendingFileCount);
        Assert.Equal(workspace.RemoteUrl, after.RemoteUrl);
    }

    private static GitPublishService CreateService()
    {
        var options = Options.Create(new GitOptions());

        var runner = new GitCommandRunner(
            options,
            NullLogger<GitCommandRunner>.Instance);

        // A file:// remote needs no credentials.
        return new GitPublishService(
            runner,
            new StubCredentialProvider(null),
            options,
            NullLogger<GitPublishService>.Instance);
    }

    private static bool GitIsAvailable()
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = "git",
                Arguments = "--version",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            });

            if (process is null)
            {
                return false;
            }

            process.WaitForExit(10_000);

            return process.ExitCode == 0;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>
    /// A temporary project folder plus a bare repository acting as the
    /// remote, both removed when the test finishes.
    /// </summary>
    private sealed class GitWorkspace : IDisposable
    {
        private readonly string _root;

        public GitWorkspace()
        {
            _root = Path.Combine(
                Path.GetTempPath(),
                "devassistant-git-tests",
                Guid.NewGuid().ToString("N"));

            ProjectPath = Path.Combine(_root, "project");
            RemotePath = Path.Combine(_root, "remote.git");

            Directory.CreateDirectory(ProjectPath);
            Directory.CreateDirectory(RemotePath);

            Run(RemotePath, "init", "--bare", "-b", "main");

            RemoteUrl = new Uri(RemotePath).AbsoluteUri;
        }

        public string ProjectPath { get; }

        public string RemotePath { get; }

        public string RemoteUrl { get; }

        public string RunInRemote(params string[] arguments)
        {
            return Run(RemotePath, arguments);
        }

        private static string Run(
            string workingDirectory,
            params string[] arguments)
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = "git",
                WorkingDirectory = workingDirectory,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            foreach (var argument in arguments)
            {
                startInfo.ArgumentList.Add(argument);
            }

            using var process = Process.Start(startInfo)
                ?? throw new InvalidOperationException(
                    "Unable to start git.");

            var output = process.StandardOutput.ReadToEnd();
            var error = process.StandardError.ReadToEnd();

            process.WaitForExit(60_000);

            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException(
                    $"git {string.Join(' ', arguments)} failed: {error}");
            }

            return output;
        }

        public void Dispose()
        {
            try
            {
                if (Directory.Exists(_root))
                {
                    // Git marks object files read-only.
                    foreach (var file in Directory.EnumerateFiles(
                        _root, "*", SearchOption.AllDirectories))
                    {
                        File.SetAttributes(file, FileAttributes.Normal);
                    }

                    Directory.Delete(_root, recursive: true);
                }
            }
            catch (Exception)
            {
                // Leftover temp folders are harmless.
            }
        }
    }
}
