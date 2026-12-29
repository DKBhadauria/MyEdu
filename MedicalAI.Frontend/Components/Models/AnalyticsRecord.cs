namespace MedicalAI.Frontend.Models;
public class AnalyticsRecord
{
    public int Id { get; set; }

    public int Score { get; set; }

    public string Weakness { get; set; } = string.Empty;

    public string Specialty { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }
}