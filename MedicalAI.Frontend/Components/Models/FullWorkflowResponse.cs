namespace MedicalAI.Frontend.Models;

public class FullWorkflowResponse
{
    public string MedicalCase { get; set; } = string.Empty;

    public List<string> Questions { get; set; } = new();

    public string Evaluation { get; set; } = string.Empty;

    public string TutorGuidance { get; set; } = string.Empty;

    //public SupervisorReviewResult SupervisorReview { get; set; } = new();
    public SupervisorReviewModel SupervisorReview { get; set; } = new();
    public object? SemanticMemory { get; set; }
    
}

public class SupervisorReviewResult
{
     public int Score { get; set; }

    public string Weakness { get; set; } = string.Empty;

    public string Specialty { get; set; } = string.Empty;

    public string SupervisorReview { get; set; } = string.Empty;
}