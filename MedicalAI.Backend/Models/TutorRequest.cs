namespace MedicalAI.Backend.Models;

public class TutorRequest
{
    public string MedicalCase { get; set; } = string.Empty;

    public string Questions { get; set; } = string.Empty;

    public string UserAnswers { get; set; } = string.Empty;

    public string Evaluation { get; set; } = string.Empty;
    
    public string SemanticMemory { get; set; } = string.Empty;
}