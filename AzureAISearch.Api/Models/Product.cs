using Azure.Search.Documents.Indexes;
using Azure.Search.Documents.Indexes.Models;

namespace AzureAISearch.Api.Models;

public class Product
{
    [SimpleField(IsKey = true, IsFilterable = true)]
    public string Id { get; set; } = string.Empty;

    [SearchableField(IsSortable = true)]
    public string Name { get; set; } = string.Empty;

    [SearchableField]
    public string Description { get; set; } = string.Empty;

    [SearchableField(IsFilterable = true, IsFacetable = true, IsSortable = true)]
    public string Category { get; set; } = string.Empty;

    [SearchableField(IsFilterable = true, IsFacetable = true, IsSortable = true)]
    public string Brand { get; set; } = string.Empty;

    [SimpleField(IsFilterable = true, IsSortable = true)]
    public double Price { get; set; }

    [SimpleField(IsFilterable = true, IsFacetable = true, IsSortable = true)]
    public double Rating { get; set; }

    [SimpleField(IsFilterable = true)]
    public bool InStock { get; set; }
}
