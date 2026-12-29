namespace MedicalAI.Backend.Contracts;
public class GenerateCaseRequest
{
    public string SemanticMemory { get; set; } = string.Empty;
    public string Difficulty { get; set; } = "Easy";
}