using AzureAISearch.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace AzureAISearch.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class DocumentsController : ControllerBase
{
    private readonly ISearchService _searchService;

    public DocumentsController(ISearchService searchService)
    {
        _searchService = searchService;
    }

    /// <summary>Retrieves a single product document by its ID.</summary>
    [HttpGet("{id}")]
    public async Task<IActionResult> Get(string id)
    {
        var product = await _searchService.GetDocumentAsync(id);
        if (product is null)
            return NotFound(new { message = $"Product '{id}' not found." });

        return Ok(product);
    }

    /// <summary>Deletes a product document from the index by its ID.</summary>
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id)
    {
        await _searchService.DeleteDocumentAsync(id);
        return Ok(new { message = $"Product '{id}' deleted from index." });
    }
}
