using DevAssistant.Infrastructure.Git;

namespace DevAssistant.UnitTests.Git;

public class GitSecretRedactorTests
{
    [Fact]
    public void Redact_ShouldReplaceSuppliedSecret()
    {
        var text = "remote: using ghp_supersecrettoken value";

        var result = GitSecretRedactor.Redact(
            text,
            ["ghp_supersecrettoken"]);

        Assert.DoesNotContain("ghp_supersecrettoken", result);
        Assert.Contains(GitSecretRedactor.Placeholder, result);
    }

    [Fact]
    public void Redact_ShouldIgnoreVeryShortValues()
    {
        // Short values would match everywhere and destroy the output.
        var result = GitSecretRedactor.Redact("abc def", ["ab"]);

        Assert.Equal("abc def", result);
    }

    [Fact]
    public void Redact_ShouldRemoveCredentialsEmbeddedInUrl()
    {
        var text =
            "fatal: unable to access " +
            "'https://user:ghp_token@github.com/owner/repo.git/'";

        var result = GitSecretRedactor.Redact(text, null);

        Assert.DoesNotContain("ghp_token", result);
        Assert.Contains("https://github.com/owner/repo.git", result);
    }

    [Fact]
    public void StripCredentials_ShouldRemoveUserInfo()
    {
        var result = GitSecretRedactor.StripCredentials(
            "https://someone:token@github.com/owner/repo.git");

        Assert.StartsWith("https://github.com/", result);
        Assert.DoesNotContain("token", result);
    }

    [Fact]
    public void StripCredentials_ShouldLeavePlainUrlIntact()
    {
        const string url = "https://github.com/owner/repo.git";

        Assert.Equal(url, GitSecretRedactor.StripCredentials(url));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void StripCredentials_ShouldHandleEmptyInput(string? input)
    {
        Assert.Equal(string.Empty, GitSecretRedactor.StripCredentials(input));
    }
}
