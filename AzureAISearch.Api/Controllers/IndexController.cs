using AzureAISearch.Api.Data;
using AzureAISearch.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace AzureAISearch.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class IndexController : ControllerBase
{
    private readonly ISearchService _searchService;

    public IndexController(ISearchService searchService)
    {
        _searchService = searchService;
    }

    /// <summary>Creates the 'products' index in Azure AI Search.</summary>
    [HttpPost("create")]
    public async Task<IActionResult> Create()
    {
        await _searchService.CreateIndexAsync();
        return Ok(new { message = "Index 'products' created successfully." });
    }

    /// <summary>Drops the 'products' index from Azure AI Search.</summary>
    [HttpDelete]
    public async Task<IActionResult> Delete()
    {
        await _searchService.DeleteIndexAsync();
        return Ok(new { message = "Index 'products' deleted successfully." });
    }

    /// <summary>Uploads 50 sample products to the index.</summary>
    [HttpPost("seed")]
    public async Task<IActionResult> Seed()
    {
        var products = SeedData.GetProducts();
        await _searchService.UploadDocumentsAsync(products);
        return Ok(new { message = $"{products.Count} products uploaded successfully." });
    }
}
