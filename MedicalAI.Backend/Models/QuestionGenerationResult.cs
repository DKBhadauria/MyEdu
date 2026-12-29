namespace MedicalAI.Backend.Models;
public class QuestionGenerationResult
{
     public bool Success { get; set; }

    public string ErrorMessage { get; set; } = string.Empty;

    public List<string> Questions { get; set; } = new();
}