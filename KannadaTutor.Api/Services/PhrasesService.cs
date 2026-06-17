using System.Text.Json;
using KannadaTutor.Api.Models;

namespace KannadaTutor.Api.Services;

public class PhrasesService
{
    private readonly List<PhraseDto> _phrases;

    public PhrasesService(IWebHostEnvironment env)
    {
        var path = Path.Combine(env.ContentRootPath, "Data", "CommonPhrases.json");
        var json = File.ReadAllText(path);
        _phrases = JsonSerializer.Deserialize<List<PhraseDto>>(json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? [];
    }

    public IEnumerable<PhraseDto> GetAll() => _phrases;

    public IEnumerable<PhraseDto> GetByCategory(string category) =>
        _phrases.Where(p => p.Category.Equals(category, StringComparison.OrdinalIgnoreCase));

    public IEnumerable<string> GetCategories() =>
        _phrases.Select(p => p.Category).Distinct(StringComparer.OrdinalIgnoreCase);
}
