namespace DevAssistant.Infrastructure.Options;

public class OllamaOptions
{
    public string BaseUrl { get; set; } = "http://localhost:11434";

    public string Model { get; set; } = string.Empty;

    public int TimeoutSeconds { get; set; } = 10;
}