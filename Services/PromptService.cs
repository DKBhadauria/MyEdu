using System.Text.Json;

namespace MistralCpu.Api.Services;

public class PromptService
{
    public Dictionary<string, PromptDefinition> Categories { get; }

    public PromptService()
    {
        var json = File.ReadAllText("prompts.json");
        using var doc = JsonDocument.Parse(json);

        Categories = doc.RootElement
            .GetProperty("categories")
            .EnumerateObject()
            .ToDictionary(
                c => c.Name,
                c => new PromptDefinition
                {
                    MaxTokens = c.Value.GetProperty("max_tokens").GetInt32(),
                    Template = string.Join(
                        "\n",
                        c.Value.GetProperty("template")
                               .EnumerateArray()
                               .Select(t => t.GetString()))
                });
    }
}

public class PromptDefinition
{
    public string Template { get; set; } = "";
    public int MaxTokens { get; set; }
}
