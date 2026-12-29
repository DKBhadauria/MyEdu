namespace MedicalAI.Frontend.Models;

public class SupervisorRequest
{
    public string MedicalCase { get; set; } = string.Empty;

    public string Questions { get; set; } = string.Empty;

    public string Evaluation { get; set; } = string.Empty;

    public string TutorGuidance { get; set; } = string.Empty;
}