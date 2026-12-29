using DevAssistant.Infrastructure.Git;
using DevAssistant.Infrastructure.Options;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace DevAssistant.UnitTests.Git;

public class FileGitCredentialProviderTests
{
    [Fact]
    public void Parse_ShouldReadSectionPerHost()
    {
        var lines = new[]
        {
            "# comment",
            "; another comment",
            "[github.com]",
            "username = alice",
            "token = ghp_alicetoken",
            string.Empty,
            "[gitlab.com]",
            "username = bob",
            "token = glpat_bobtoken"
        };

        var entries = FileGitCredentialProvider.Parse(lines);

        Assert.Equal(2, entries.Count);

        var github = entries.Single(x => x.Host == "github.com");

        Assert.Equal("alice", github.Username);
        Assert.Equal("ghp_alicetoken", github.Token);
        Assert.True(github.IsUsable);

        var gitlab = entries.Single(x => x.Host == "gitlab.com");

        Assert.Equal("bob", gitlab.Username);
    }

    [Fact]
    public void Parse_ShouldAcceptFileWithoutSectionHeader()
    {
        var lines = new[]
        {
            "username=alice",
            "token=ghp_alicetoken"
        };

        var entry = Assert.Single(FileGitCredentialProvider.Parse(lines));

        Assert.Equal("default", entry.Host);
        Assert.True(entry.IsUsable);
    }

    [Fact]
    public void Parse_ShouldAcceptAlternativeKeyNames()
    {
        var lines = new[]
        {
            "[github.com]",
            "user = alice",
            "personal-access-token = ignored",
            "password = ghp_alicetoken"
        };

        var entry = Assert.Single(FileGitCredentialProvider.Parse(lines));

        Assert.Equal("alice", entry.Username);
        Assert.Equal("ghp_alicetoken", entry.Token);
    }

    [Fact]
    public void Parse_ShouldNormaliseSectionWrittenAsUrl()
    {
        var lines = new[]
        {
            "[https://github.com/owner/repo.git]",
            "username = alice",
            "token = ghp_alicetoken"
        };

        var entry = Assert.Single(FileGitCredentialProvider.Parse(lines));

        Assert.Equal("github.com", entry.Host);
    }

    [Fact]
    public void Parse_ShouldStripSurroundingQuotes()
    {
        var lines = new[]
        {
            "[github.com]",
            "username = \"alice\"",
            "token = \"ghp_alicetoken\""
        };

        var entry = Assert.Single(FileGitCredentialProvider.Parse(lines));

        Assert.Equal("alice", entry.Username);
        Assert.Equal("ghp_alicetoken", entry.Token);
    }

    [Fact]
    public void Parse_ShouldMarkIncompleteEntryAsUnusable()
    {
        var lines = new[]
        {
            "[github.com]",
            "username = alice"
        };

        var entry = Assert.Single(FileGitCredentialProvider.Parse(lines));

        Assert.False(entry.IsUsable);
    }

    [Theory]
    [InlineData("https://github.com/owner/repo.git", "github.com")]
    [InlineData("https://user@dev.azure.com/org/p/_git/r", "dev.azure.com")]
    [InlineData("git@github.com:owner/repo.git", "github.com")]
    [InlineData("not a url", null)]
    [InlineData("", null)]
    public void ExtractHost_ShouldHandleCommonRemoteFormats(
        string input,
        string? expected)
    {
        Assert.Equal(
            expected,
            FileGitCredentialProvider.ExtractHost(input));
    }

    [Fact]
    public async Task GetForRemoteAsync_ShouldReturnMatchingHost()
    {
        using var file = new TemporaryCredentialsFile(
            """
            [github.com]
            username = alice
            token = ghp_alicetoken

            [gitlab.com]
            username = bob
            token = glpat_bobtoken
            """);

        var provider = Create(file.Path);

        var credential = await provider.GetForRemoteAsync(
            "https://github.com/owner/repo.git");

        Assert.NotNull(credential);
        Assert.Equal("alice", credential.Username);
        Assert.Equal("ghp_alicetoken", credential.Token);
        Assert.Equal("github.com", credential.Host);
    }

    [Fact]
    public async Task GetForRemoteAsync_ShouldFallBackToDefaultEntry()
    {
        using var file = new TemporaryCredentialsFile(
            """
            username = alice
            token = ghp_alicetoken
            """);

        var provider = Create(file.Path);

        var credential = await provider.GetForRemoteAsync(
            "https://example.com/owner/repo.git");

        Assert.NotNull(credential);
        Assert.Equal("alice", credential.Username);
    }

    [Fact]
    public async Task GetForRemoteAsync_ShouldPreferExactHostOverDefault()
    {
        using var file = new TemporaryCredentialsFile(
            """
            username = fallback
            token = fallback_token

            [github.com]
            username = alice
            token = ghp_alicetoken
            """);

        var provider = Create(file.Path);

        var credential = await provider.GetForRemoteAsync(
            "https://github.com/owner/repo.git");

        Assert.NotNull(credential);
        Assert.Equal("alice", credential.Username);
    }

    [Fact]
    public async Task GetForRemoteAsync_ShouldReturnNullWhenFileMissing()
    {
        var missing = Path.Combine(
            Path.GetTempPath(),
            Guid.NewGuid().ToString("N"),
            "git-credentials.txt");

        var provider = Create(missing);

        var credential = await provider.GetForRemoteAsync(
            "https://github.com/owner/repo.git");

        Assert.Null(credential);
    }

    [Fact]
    public async Task DescribeAsync_ShouldListHostsWithoutExposingTokens()
    {
        using var file = new TemporaryCredentialsFile(
            """
            [github.com]
            username = alice
            token = ghp_alicetoken
            """);

        var provider = Create(file.Path);

        var info = await provider.DescribeAsync();

        Assert.True(info.Exists);
        Assert.Equal("github.com", Assert.Single(info.ConfiguredHosts));
        Assert.Null(info.Problem);

        // The description is shown in the UI, so it must carry no secret.
        Assert.DoesNotContain(
            "ghp_alicetoken",
            string.Join(
                "|",
                info.FilePath,
                info.Problem,
                string.Join(",", info.ConfiguredHosts)));
    }

    [Fact]
    public async Task DescribeAsync_ShouldReportMissingFile()
    {
        var missing = Path.Combine(
            Path.GetTempPath(),
            Guid.NewGuid().ToString("N"),
            "git-credentials.txt");

        var info = await Create(missing).DescribeAsync();

        Assert.False(info.Exists);
        Assert.NotNull(info.Problem);
    }

    [Fact]
    public async Task DescribeAsync_ShouldReportEntryWithoutToken()
    {
        using var file = new TemporaryCredentialsFile(
            """
            [github.com]
            username = alice
            """);

        var info = await Create(file.Path).DescribeAsync();

        Assert.True(info.Exists);
        Assert.Empty(info.ConfiguredHosts);
        Assert.NotNull(info.Problem);
    }

    private static FileGitCredentialProvider Create(string path)
    {
        return new FileGitCredentialProvider(
            Options.Create(new GitOptions { CredentialsFilePath = path }),
            NullLogger<FileGitCredentialProvider>.Instance);
    }

    private sealed class TemporaryCredentialsFile : IDisposable
    {
        public TemporaryCredentialsFile(string contents)
        {
            Path = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                Guid.NewGuid().ToString("N") + ".txt");

            File.WriteAllText(Path, contents);
        }

        public string Path { get; }

        public void Dispose()
        {
            try
            {
                if (File.Exists(Path))
                {
                    File.Delete(Path);
                }
            }
            catch (IOException)
            {
                // A leftover temp file is not worth failing a test over.
            }
        }
    }
}
