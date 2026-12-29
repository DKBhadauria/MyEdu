namespace MedicalAI.Backend.Configurations;

public class GeminiSettings
{
    public string ApiKey { get; set; } = string.Empty;

    public string BaseUrl { get; set; } = string.Empty;

    public string Model { get; set; } = string.Empty;

    public int RetryCount { get; set; }

    public int RetryDelaySeconds { get; set; }

    public PromptSettings Prompts { get; set; } = new();
}

public class PromptSettings
{
    public string MedicalCasePrompt { get; set; } = string.Empty;
    public string QuestionGenerationPrompt { get; set; } = string.Empty;
    public string EvaluationPrompt { get; set; } = string.Empty;
    public string TutorPrompt { get; set; } = string.Empty;
    public string SupervisorPrompt { get; set; } = string.Empty;
}