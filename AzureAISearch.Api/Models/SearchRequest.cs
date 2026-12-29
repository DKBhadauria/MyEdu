namespace AzureAISearch.Api.Models;

public class SearchRequest
{
    public string? Q { get; set; }
    public string? Category { get; set; }
    public string? Brand { get; set; }
    public double? MinPrice { get; set; }
    public double? MaxPrice { get; set; }
    public bool? InStock { get; set; }
    public string? OrderBy { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
