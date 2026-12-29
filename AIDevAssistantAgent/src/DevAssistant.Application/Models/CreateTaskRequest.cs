using DevAssistant.Domain.Enums;

namespace DevAssistant.Application.Models;

public sealed class CreateTaskRequest
{
    public TaskType TaskType { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? RequestedScope { get; set; }
    public int? RepositoryId { get; set; }
}