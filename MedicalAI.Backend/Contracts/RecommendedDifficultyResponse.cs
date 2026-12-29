namespace MedicalAI.Backend.Contracts;

public class RecommendedDifficultyResponse
{
    public string Difficulty { get; set; } = "Easy";

    public string Weakness { get; set; } = string.Empty;

    public string Specialty { get; set; } = string.Empty;

    public string ImprovementArea { get; set; } = string.Empty;
}