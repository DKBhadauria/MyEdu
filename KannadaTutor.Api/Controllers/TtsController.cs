using KannadaTutor.Api.Models;
using KannadaTutor.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace KannadaTutor.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class TtsController : ControllerBase
{
    private readonly TtsService _tts;

    public TtsController(TtsService tts)
    {
        _tts = tts;
    }

    [HttpPost]
    public async Task<IActionResult> Synthesize([FromBody] TtsRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.KannadaText))
            return BadRequest("KannadaText is required.");

        var audioBytes = await _tts.SynthesizeAsync(request.KannadaText, ct);
        return File(audioBytes, "audio/mpeg");
    }
}
