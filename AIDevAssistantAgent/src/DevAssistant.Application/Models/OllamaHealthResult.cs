namespace DevAssistant.Application.Models;

public class OllamaHealthResult
{
    public bool IsReachable { get; set; }

    public bool ModelAvailable { get; set; }

    public string ConfiguredModel { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;

    public string? Error { get; set; }
}