using System.Text.RegularExpressions;

namespace GmailRagAssistant.Core.Prompts;

/// <summary>
/// Loads prompt templates from the repo's /Prompts folder and renders {{placeholder}} tokens.
/// Front-matter (the --- delimited block at the top of each file) is metadata for humans/agents
/// authoring prompts and is stripped before rendering.
/// </summary>
public interface IPromptTemplateLoader
{
    Task<string> RenderAsync(string promptName, IReadOnlyDictionary<string, string> variables, CancellationToken cancellationToken = default);
}

public sealed class PromptTemplateLoader : IPromptTemplateLoader
{
    private static readonly Regex FrontMatterPattern = new(@"\A---\r?\n.*?\r?\n---\r?\n", RegexOptions.Singleline | RegexOptions.Compiled);
    private static readonly Regex PlaceholderPattern = new(@"\{\{(\w+)\}\}", RegexOptions.Compiled);

    private readonly string _promptsDirectory;

    public PromptTemplateLoader(string promptsDirectory)
    {
        _promptsDirectory = promptsDirectory;
    }

    public async Task<string> RenderAsync(string promptName, IReadOnlyDictionary<string, string> variables, CancellationToken cancellationToken = default)
    {
        var path = Path.Combine(_promptsDirectory, $"{promptName}.md");
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"Prompt template '{promptName}' not found at {path}.", path);
        }

        var raw = await File.ReadAllTextAsync(path, cancellationToken);
        var body = FrontMatterPattern.Replace(raw, string.Empty);

        return PlaceholderPattern.Replace(body, match =>
        {
            var key = match.Groups[1].Value;
            return variables.TryGetValue(key, out var value)
                ? value
                : throw new InvalidOperationException($"Prompt '{promptName}' references undefined variable '{{{{{key}}}}}'.");
        });
    }
}
