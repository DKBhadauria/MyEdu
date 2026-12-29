namespace DevAssistant.Infrastructure.Options;

public sealed class TaskExecutionOptions
{
    public const string SectionName = "TaskExecution";

    public int TimeoutSeconds { get; set; } = 600;
}