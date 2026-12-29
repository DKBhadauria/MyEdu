namespace MedicalAI.Frontend.Models;

public class EvaluateSessionRequest
{
    public string MedicalCase { get; set; } = string.Empty;

    public string Questions { get; set; } = string.Empty;

    public List<string> UserAnswers { get; set; } = new();
}