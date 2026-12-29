namespace MedicalAI.Frontend.Models;

public class EvaluationResponse
{
    public string Evaluation { get; set; } = string.Empty;
    public string TutorGuidance { get; set; } = string.Empty;
    public SupervisorReviewModel SupervisorReview { get; set; } = new();
    public object? SemanticMemory { get; set; }
}