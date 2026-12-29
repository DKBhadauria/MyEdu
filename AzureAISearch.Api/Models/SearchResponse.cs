namespace AzureAISearch.Api.Models;

public class SearchResponse
{
    public long TotalCount { get; set; }
    public IList<ProductResult> Results { get; set; } = new List<ProductResult>();
    public IDictionary<string, IList<FacetValue>> Facets { get; set; } = new Dictionary<string, IList<FacetValue>>();
}

public class ProductResult
{
    public double? Score { get; set; }
    public Product Document { get; set; } = new();
}

public class FacetValue
{
    public string Value { get; set; } = string.Empty;
    public long Count { get; set; }
}
