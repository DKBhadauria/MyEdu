
using Microsoft.AspNetCore.Mvc;
using MistralCpu.Api.Services;
using MistralCpu.Api.Model;

namespace MistralCpu.Api.Controllers;


[ApiController]
[Route("classify")]
public class ClassificationController : ControllerBase
{
    private readonly PromptService _promptService;
    private readonly LlmService _llm;

    public ClassificationController(
        PromptService promptService,
        LlmService llm)
    {
        _promptService = promptService;
        _llm = llm;
    }

    [HttpPost]
    public async Task<IActionResult> Classify([FromBody] ClassifyRequest request)
    {
        if (!_promptService.Categories.TryGetValue(request.Category, out var def))
        {
            return BadRequest($"Unknown category: {request.Category}");
        }

        var prompt = def.Template.Replace("{utterance}", request.Utterance);

        var output = await _llm.RunAsync(prompt, def.MaxTokens);

        return Ok(new ClassifyResponse
        {
            Category = request.Category,
            Output = output
        });
    }
}
