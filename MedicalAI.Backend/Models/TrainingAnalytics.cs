namespace MedicalAI.Backend.Models;

public class TrainingAnalytics
{
    public int Id { get; set; }

    public string Specialty { get; set; } = string.Empty;

    public int Score { get; set; }

    public string Weakness { get; set; } = string.Empty;

    public string Difficulty { get; set; } = string.Empty;

    public string ImprovementArea { get; set; } = string.Empty;

    public string RecommendedNextCase { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}