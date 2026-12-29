using AzureAISearch.Api.Models;
using AzureAISearch.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace AzureAISearch.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class SearchController : ControllerBase
{
    private readonly ISearchService _searchService;

    public SearchController(ISearchService searchService)
    {
        _searchService = searchService;
    }

    /// <summary>
    /// Full-text search with optional filters and facets.
    /// Returns matched products, total count, and facet counts for Category, Brand, and Rating.
    /// </summary>
    /// <param name="q">Search query. Use * to return all documents.</param>
    /// <param name="category">Filter by exact category (Electronics, Clothing, Books, Home, Sports).</param>
    /// <param name="brand">Filter by exact brand name.</param>
    /// <param name="minPrice">Minimum price filter.</param>
    /// <param name="maxPrice">Maximum price filter.</param>
    /// <param name="inStock">Filter by stock availability.</param>
    /// <param name="orderBy">Sort field and direction, e.g. "Price asc" or "Rating desc".</param>
    /// <param name="page">Page number (1-based).</param>
    /// <param name="pageSize">Results per page (default 10).</param>
    [HttpGet]
    public async Task<IActionResult> Search(
        [FromQuery] string? q,
        [FromQuery] string? category,
        [FromQuery] string? brand,
        [FromQuery] double? minPrice,
        [FromQuery] double? maxPrice,
        [FromQuery] bool? inStock,
        [FromQuery] string? orderBy,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10)
    {
        var request = new SearchRequest
        {
            Q = q,
            Category = category,
            Brand = brand,
            MinPrice = minPrice,
            MaxPrice = maxPrice,
            InStock = inStock,
            OrderBy = orderBy,
            Page = page,
            PageSize = pageSize
        };

        var result = await _searchService.SearchAsync(request);
        return Ok(result);
    }
}
