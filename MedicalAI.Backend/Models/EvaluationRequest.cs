namespace MedicalAI.Backend.Models;

public class EvaluationRequest
{
    public string MedicalCase { get; set; } = string.Empty;

     public List<string> Questions { get; set; } = new();

    //public string UserAnswers { get; set; } = string.Empty;
    public List<string> UserAnswers { get; set; } = new();
}