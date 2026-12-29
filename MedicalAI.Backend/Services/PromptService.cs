namespace MedicalAI.Backend.Services;

public class PromptService
{
    private readonly IWebHostEnvironment _environment;

    public PromptService(IWebHostEnvironment environment)
    {
        _environment = environment;
    }

    public string GetPrompt(string fileName)
    {
        var path = Path.Combine(
            _environment.ContentRootPath,
            "Prompts",
            fileName);

        return File.ReadAllText(path);
    }
}