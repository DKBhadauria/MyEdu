using KannadaTutor.Api.Models;
using KannadaTutor.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace KannadaTutor.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PhrasesController : ControllerBase
{
    private readonly PhrasesService _phrases;

    public PhrasesController(PhrasesService phrases)
    {
        _phrases = phrases;
    }

    [HttpGet]
    public ActionResult<IEnumerable<PhraseDto>> GetAll([FromQuery] string? category)
    {
        var result = string.IsNullOrEmpty(category)
            ? _phrases.GetAll()
            : _phrases.GetByCategory(category);
        return Ok(result);
    }

    [HttpGet("categories")]
    public ActionResult<IEnumerable<string>> GetCategories() =>
        Ok(_phrases.GetCategories());
}
