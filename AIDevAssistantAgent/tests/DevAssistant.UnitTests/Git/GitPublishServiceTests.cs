using DevAssistant.Application.Models;
using DevAssistant.Domain.Enums;
using DevAssistant.Infrastructure.Git;
using DevAssistant.Infrastructure.Options;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace DevAssistant.UnitTests.Git;

public class GitPublishServiceTests
{
    private const string Token = "ghp_verysecrettokenvalue";
    private const string RemoteUrl = "https://github.com/owner/repo.git";

    [Fact]
    public async Task PublishAsync_ShouldCommitAndPush()
    {
        using var folder = new TemporaryFolder();

        var runner = new FakeGitCommandRunner(
            arguments => HappyPath(arguments, isRepository: false));

        var service = Create(runner);

        var result = await service.PublishAsync(Request(folder.Path));

        Assert.Equal(GitPublishStatus.Succeeded, result.Status);
        Assert.True(result.Succeeded);
        Assert.Equal(2, result.FilesCommitted);
        Assert.Equal("abc123", result.CommitSha);
        Assert.Null(result.ErrorMessage);

        Assert.True(runner.Ran("init", "-b", "main"));
        Assert.True(runner.Ran("add", "--all"));
        Assert.True(runner.Ran("commit", "-m", "Initial commit"));
        Assert.True(runner.Ran("remote", "add", "origin", RemoteUrl));
        Assert.True(runner.Ran("push", "--set-upstream", "origin", "main"));
    }

    [Fact]
    public async Task PublishAsync_ShouldNeverExposeTokenInLog()
    {
        using var folder = new TemporaryFolder();

        var runner = new FakeGitCommandRunner(
            arguments => HappyPath(arguments, isRepository: false));

        var result = await Create(runner).PublishAsync(Request(folder.Path));

        var log = string.Join("\n", result.Log);

        Assert.DoesNotContain(Token, log);
        Assert.DoesNotContain(Token, result.RemoteUrl);
    }

    [Fact]
    public async Task PublishAsync_ShouldKeepTokenOffTheCommandLine()
    {
        using var folder = new TemporaryFolder();

        var runner = new FakeGitCommandRunner(
            arguments => HappyPath(arguments, isRepository: false));

        await Create(runner).PublishAsync(Request(folder.Path));

        // The token must reach git through the credential file only.
        foreach (var call in runner.Calls)
        {
            Assert.DoesNotContain(
                call,
                argument => argument.Contains(
                    Token,
                    StringComparison.Ordinal));
        }
    }

    [Fact]
    public async Task PublishAsync_ShouldDeleteTemporaryCredentialFile()
    {
        using var folder = new TemporaryFolder();

        var runner = new FakeGitCommandRunner(
            arguments => HappyPath(arguments, isRepository: false));

        await Create(runner).PublishAsync(Request(folder.Path));

        var pushCall = runner.FindCall("push");

        Assert.NotNull(pushCall);

        var helperArgument = pushCall.Single(
            x => x.StartsWith(
                "credential.helper=store",
                StringComparison.Ordinal));

        var credentialPath = helperArgument
            .Split('"')[1]
            .Replace('/', Path.DirectorySeparatorChar);

        Assert.False(
            File.Exists(credentialPath),
            "The temporary credential file must be removed after a push.");
    }

    [Fact]
    public async Task PublishAsync_ShouldNotWriteTokenIntoRepositoryRemote()
    {
        using var folder = new TemporaryFolder();

        var runner = new FakeGitCommandRunner(
            arguments => HappyPath(arguments, isRepository: false));

        await Create(runner).PublishAsync(
            Request(
                folder.Path,
                remoteUrl: "https://alice:ghp_leaked@github.com/owner/repo.git"));

        var remoteCall = runner.FindCall("remote", "add", "origin");

        Assert.NotNull(remoteCall);
        Assert.Contains(RemoteUrl, remoteCall);
        Assert.DoesNotContain(
            remoteCall,
            argument => argument.Contains(
                "ghp_leaked",
                StringComparison.Ordinal));
    }

    [Fact]
    public async Task PublishAsync_ShouldWriteCredentialFileWithBareLineFeed()
    {
        using var folder = new TemporaryFolder();

        string? captured = null;

        var runner = new FakeGitCommandRunner(arguments =>
        {
            if (Matches(arguments, "push"))
            {
                // Read the file while the push is "running", before cleanup.
                var helper = arguments.Single(x => x.StartsWith(
                    "credential.helper=store", StringComparison.Ordinal));

                var path = helper.Split('"')[1]
                    .Replace('/', Path.DirectorySeparatorChar);

                captured = File.ReadAllText(path);
            }

            return HappyPath(arguments, isRepository: true);
        });

        await Create(runner).PublishAsync(Request(folder.Path));

        Assert.NotNull(captured);

        // git's store helper only strips "\n"; a "\r" breaks host matching.
        Assert.DoesNotContain("\r", captured);
        Assert.EndsWith("@github.com\n", captured);
    }

    [Fact]
    public async Task PublishAsync_ShouldReportNothingToPublish()
    {
        using var folder = new TemporaryFolder();

        var runner = new FakeGitCommandRunner(arguments =>
        {
            // Nothing staged and the remote already has everything.
            if (Matches(arguments, "diff", "--cached", "--name-only"))
            {
                return FakeGitCommandRunner.Ok(string.Empty);
            }

            if (Matches(arguments, "push"))
            {
                return FakeGitCommandRunner.Ok("Everything up-to-date");
            }

            return HappyPath(arguments, isRepository: true);
        });

        var result = await Create(runner).PublishAsync(Request(folder.Path));

        Assert.Equal(GitPublishStatus.NothingToPublish, result.Status);
        Assert.True(result.Succeeded);
        Assert.False(runner.Ran("commit"));
    }

    [Fact]
    public async Task PublishAsync_ShouldFailWhenNoCredentialIsConfigured()
    {
        using var folder = new TemporaryFolder();

        var runner = new FakeGitCommandRunner(
            arguments => HappyPath(arguments, isRepository: false));

        var service = CreateWithoutCredential(runner);

        var result = await service.PublishAsync(Request(folder.Path));

        Assert.Equal(GitPublishStatus.Failed, result.Status);
        Assert.Contains("github.com", result.ErrorMessage);
        Assert.Empty(runner.Calls);
    }

    [Fact]
    public async Task PublishAsync_ShouldExplainAuthenticationFailure()
    {
        using var folder = new TemporaryFolder();

        var runner = new FakeGitCommandRunner(arguments =>
            Matches(arguments, "push")
                ? FakeGitCommandRunner.Fail(
                    "remote: Authentication failed for 'https://github.com'")
                : HappyPath(arguments, isRepository: true));

        var result = await Create(runner).PublishAsync(Request(folder.Path));

        Assert.Equal(GitPublishStatus.Failed, result.Status);
        Assert.Contains("credentials", result.ErrorMessage);
    }

    [Fact]
    public async Task PublishAsync_ShouldExplainRejectedPush()
    {
        using var folder = new TemporaryFolder();

        var runner = new FakeGitCommandRunner(arguments =>
            Matches(arguments, "push")
                ? FakeGitCommandRunner.Fail(
                    "! [rejected] main -> main (non-fast-forward)")
                : HappyPath(arguments, isRepository: true));

        var result = await Create(runner).PublishAsync(Request(folder.Path));

        Assert.Equal(GitPublishStatus.Failed, result.Status);
        Assert.Contains("force push", result.ErrorMessage);
    }

    [Fact]
    public async Task PublishAsync_ShouldPassForceFlagWhenRequested()
    {
        using var folder = new TemporaryFolder();

        var runner = new FakeGitCommandRunner(
            arguments => HappyPath(arguments, isRepository: true));

        var request = Request(folder.Path);
        request.ForcePush = true;

        await Create(runner).PublishAsync(request);

        var pushCall = runner.FindCall("push");

        Assert.NotNull(pushCall);
        Assert.Contains("--force", pushCall);
    }

    [Fact]
    public async Task PublishAsync_ShouldRejectMissingFolder()
    {
        var missing = Path.Combine(
            Path.GetTempPath(),
            Guid.NewGuid().ToString("N"));

        var runner = new FakeGitCommandRunner(
            _ => FakeGitCommandRunner.Ok());

        var result = await Create(runner).PublishAsync(Request(missing));

        Assert.Equal(GitPublishStatus.Failed, result.Status);
        Assert.Contains("does not exist", result.ErrorMessage);
        Assert.Empty(runner.Calls);
    }

    [Fact]
    public async Task PublishAsync_ShouldRejectInvalidRemoteUrl()
    {
        using var folder = new TemporaryFolder();

        var runner = new FakeGitCommandRunner(
            _ => FakeGitCommandRunner.Ok());

        var result = await Create(runner).PublishAsync(
            Request(folder.Path, remoteUrl: "not-a-url"));

        Assert.Equal(GitPublishStatus.Failed, result.Status);
        Assert.Contains("not valid", result.ErrorMessage);
        Assert.Empty(runner.Calls);
    }

    [Fact]
    public async Task PublishAsync_ShouldRejectUnsafeBranchName()
    {
        using var folder = new TemporaryFolder();

        var runner = new FakeGitCommandRunner(
            _ => FakeGitCommandRunner.Ok());

        var request = Request(folder.Path);
        request.Branch = "--upload-pack=evil";

        var result = await Create(runner).PublishAsync(request);

        Assert.Equal(GitPublishStatus.Failed, result.Status);
        Assert.Contains("not a valid branch name", result.ErrorMessage);
        Assert.Empty(runner.Calls);
    }

    [Fact]
    public async Task InspectAsync_ShouldReportExistingRepository()
    {
        using var folder = new TemporaryFolder();

        var runner = new FakeGitCommandRunner(arguments =>
        {
            if (Matches(arguments, "rev-parse", "--is-inside-work-tree"))
            {
                return FakeGitCommandRunner.Ok("true");
            }

            if (Matches(arguments, "rev-parse", "--abbrev-ref", "HEAD"))
            {
                return FakeGitCommandRunner.Ok("develop");
            }

            if (Matches(arguments, "remote", "get-url", "origin"))
            {
                return FakeGitCommandRunner.Ok(
                    "https://alice:ghp_leaked@github.com/owner/repo.git");
            }

            if (Matches(arguments, "status", "--porcelain"))
            {
                return FakeGitCommandRunner.Ok(
                    " M src/Program.cs\n?? README.md");
            }

            return FakeGitCommandRunner.Ok();
        });

        var status = await Create(runner).InspectAsync(folder.Path);

        Assert.True(status.PathExists);
        Assert.True(status.IsGitRepository);
        Assert.Equal("develop", status.CurrentBranch);
        Assert.Equal(2, status.PendingFileCount);

        // A remote that carries a token must never be shown as-is.
        Assert.DoesNotContain("ghp_leaked", status.RemoteUrl);
    }

    [Fact]
    public async Task InspectAsync_ShouldReportFolderThatIsNotARepository()
    {
        using var folder = new TemporaryFolder();

        File.WriteAllText(
            Path.Combine(folder.Path, "Program.cs"),
            "// code");

        var runner = new FakeGitCommandRunner(
            _ => FakeGitCommandRunner.Fail("not a git repository"));

        var status = await Create(runner).InspectAsync(folder.Path);

        Assert.True(status.PathExists);
        Assert.False(status.IsGitRepository);
        Assert.Equal(1, status.PendingFileCount);
        Assert.Contains(
            status.Warnings,
            x => x.Contains("not a Git repository"));
        Assert.Contains(
            status.Warnings,
            x => x.Contains(".gitignore"));
    }

    [Fact]
    public async Task InspectAsync_ShouldReportMissingFolder()
    {
        var missing = Path.Combine(
            Path.GetTempPath(),
            Guid.NewGuid().ToString("N"));

        var runner = new FakeGitCommandRunner(
            _ => FakeGitCommandRunner.Ok());

        var status = await Create(runner).InspectAsync(missing);

        Assert.False(status.PathExists);
        Assert.NotNull(status.Problem);
        Assert.Empty(runner.Calls);
    }

    [Fact]
    public void ParsePorcelain_ShouldReportRenameTarget()
    {
        var files = GitPublishService.ParsePorcelain(
            "R  old/name.cs -> new/name.cs");

        Assert.Contains("new/name.cs", Assert.Single(files));
    }

    private static GitPublishRequest Request(
        string localPath,
        string remoteUrl = RemoteUrl)
    {
        return new GitPublishRequest
        {
            LocalPath = localPath,
            RemoteUrl = remoteUrl,
            Branch = "main",
            CommitMessage = "Initial commit"
        };
    }

    private static GitPublishService Create(FakeGitCommandRunner runner)
    {
        return Build(
            runner,
            new GitCredential
            {
                Host = "github.com",
                Username = "alice",
                Token = Token
            });
    }

    /// <summary>
    /// Builds a service whose credentials file has no usable entry.
    /// </summary>
    private static GitPublishService CreateWithoutCredential(
        FakeGitCommandRunner runner)
    {
        return Build(runner, credential: null);
    }

    private static GitPublishService Build(
        FakeGitCommandRunner runner,
        GitCredential? credential)
    {
        return new GitPublishService(
            runner,
            new StubCredentialProvider(credential),
            Options.Create(new GitOptions()),
            NullLogger<GitPublishService>.Instance);
    }

    /// <summary>
    /// Scripted responses for a successful publish.
    /// </summary>
    private static GitCommandResult HappyPath(
        IReadOnlyList<string> arguments,
        bool isRepository)
    {
        if (Matches(arguments, "--version"))
        {
            return FakeGitCommandRunner.Ok("git version 2.55.0");
        }

        if (Matches(arguments, "rev-parse", "--is-inside-work-tree"))
        {
            return isRepository
                ? FakeGitCommandRunner.Ok("true")
                : FakeGitCommandRunner.Fail("not a git repository");
        }

        if (Matches(arguments, "rev-parse", "--verify", "HEAD"))
        {
            return isRepository
                ? FakeGitCommandRunner.Ok("abc123")
                : FakeGitCommandRunner.Fail("unknown revision");
        }

        if (Matches(arguments, "rev-parse", "--abbrev-ref", "HEAD"))
        {
            return FakeGitCommandRunner.Ok("main");
        }

        if (Matches(arguments, "rev-parse", "HEAD"))
        {
            return FakeGitCommandRunner.Ok("abc123");
        }

        if (Matches(arguments, "diff", "--cached", "--name-only"))
        {
            return FakeGitCommandRunner.Ok("Program.cs\nREADME.md");
        }

        if (Matches(arguments, "remote", "get-url", "origin"))
        {
            return FakeGitCommandRunner.Fail("no such remote 'origin'");
        }

        return FakeGitCommandRunner.Ok();
    }

    private static bool Matches(
        IReadOnlyList<string> arguments,
        params string[] sequence)
    {
        for (var start = 0; start + sequence.Length <= arguments.Count; start++)
        {
            var matched = true;

            for (var offset = 0; offset < sequence.Length; offset++)
            {
                if (!string.Equals(
                        arguments[start + offset],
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

    private sealed class TemporaryFolder : IDisposable
    {
        public TemporaryFolder()
        {
            Path = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                "devassistant-tests",
                Guid.NewGuid().ToString("N"));

            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose()
        {
            try
            {
                if (Directory.Exists(Path))
                {
                    Directory.Delete(Path, recursive: true);
                }
            }
            catch (IOException)
            {
                // Leftover temp folders are harmless.
            }
        }
    }
}
