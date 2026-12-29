namespace MedicalAI.Backend.Models;
public class SupervisorReviewResponse
{
    public int Score { get; set; }

    public string Weakness { get; set; } = string.Empty;

    public string Specialty { get; set; } = string.Empty;

    public string SupervisorReview { get; set; } = string.Empty;

    public string Difficulty { get; set; } = string.Empty;

    public string ImprovementArea { get; set; } = string.Empty;

    public string RecommendedNextCase { get; set; } = string.Empty;
}