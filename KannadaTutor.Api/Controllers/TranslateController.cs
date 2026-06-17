using KannadaTutor.Api.Models;
using KannadaTutor.Api.Services;
using KannadaTutor.Api.Services.Llm;
using Microsoft.AspNetCore.Mvc;

namespace KannadaTutor.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class TranslateController : ControllerBase
{
    private readonly TranslationService _translation;
    private readonly ILogger<TranslateController> _logger;

    public TranslateController(TranslationService translation, ILogger<TranslateController> logger)
    {
        _translation = translation;
        _logger = logger;
    }

    [HttpPost]
    public async Task<ActionResult<TranslationResponse>> Translate(
        [FromBody] TranslationRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Text))
            return BadRequest("Text is required.");

        try
        {
            var result = await _translation.TranslateToKannadaAsync(request, ct);
            return Ok(result);
        }
        catch (AllProvidersUnavailableException ex)
        {
            _logger.LogError(ex, "All LLM providers unavailable");
            return StatusCode(503, new { error = ex.Message });
        }
    }

    [HttpPost("reverse")]
    public async Task<ActionResult<ReverseTranslationResponse>> Reverse(
        [FromBody] ReverseTranslationRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.KannadaRomanized))
            return BadRequest("KannadaRomanized is required.");

        try
        {
            var result = await _translation.TranslateFromKannadaAsync(request, ct);
            return Ok(result);
        }
        catch (AllProvidersUnavailableException ex)
        {
            _logger.LogError(ex, "All LLM providers unavailable");
            return StatusCode(503, new { error = ex.Message });
        }
    }

    [HttpPost("derive-hindi")]
    public async Task<ActionResult<object>> DeriveHindi(
        [FromBody] DeriveHindiRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.RomanKannada))
            return BadRequest("RomanKannada is required.");

        try
        {
            var hindiScript = await _translation.DeriveHindiScriptAsync(request.RomanKannada, ct);
            return Ok(new { kannadaHindiScript = hindiScript });
        }
        catch (AllProvidersUnavailableException ex)
        {
            _logger.LogError(ex, "All LLM providers unavailable");
            return StatusCode(503, new { error = ex.Message });
        }
    }
}
