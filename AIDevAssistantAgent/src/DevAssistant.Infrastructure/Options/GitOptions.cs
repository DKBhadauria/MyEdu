namespace DevAssistant.Infrastructure.Options;

public class GitOptions
{
    public const string SectionName = "Git";

    /// <summary>
    /// Path to the local text file holding Git credentials. Supports
    /// environment variables such as %USERPROFILE%. When left empty the
    /// default is %USERPROFILE%\.devassistant\git-credentials.txt.
    /// </summary>
    public string CredentialsFilePath { get; set; } = string.Empty;

    /// <summary>
    /// Branch used when a request does not name one.
    /// </summary>
    public string DefaultBranch { get; set; } = "main";

    /// <summary>
    /// Maximum run time for a single git command.
    /// </summary>
    public int CommandTimeoutSeconds { get; set; } = 120;

    /// <summary>
    /// Git executable. Resolved from PATH unless an absolute path is set.
    /// </summary>
    public string GitExecutable { get; set; } = "git";

    /// <summary>
    /// Number of changed files listed in a publish preview.
    /// </summary>
    public int PreviewFileLimit { get; set; } = 200;
}
