using Azure;
using Azure.Search.Documents;
using Azure.Search.Documents.Indexes;
using Azure.Search.Documents.Indexes.Models;
using Azure.Search.Documents.Models;
using AzureAISearch.Api.Models;
using Microsoft.Extensions.Options;

namespace AzureAISearch.Api.Services;

public class AzureSearchOptions
{
    public string Endpoint { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
    public string IndexName { get; set; } = string.Empty;
}

public class SearchService : ISearchService
{
    private readonly SearchIndexClient _indexClient;
    private readonly SearchClient _searchClient;
    private readonly string _indexName;

    public SearchService(IOptions<AzureSearchOptions> options)
    {
        var opts = options.Value;
        var endpoint = new Uri(opts.Endpoint);
        var credential = new AzureKeyCredential(opts.ApiKey);
        _indexName = opts.IndexName;

        _indexClient = new SearchIndexClient(endpoint, credential);
        _searchClient = new SearchClient(endpoint, _indexName, credential);
    }

    public async Task CreateIndexAsync()
    {
        var fieldBuilder = new FieldBuilder();
        var fields = fieldBuilder.Build(typeof(Product));

        var definition = new SearchIndex(_indexName, fields)
        {
            Suggesters =
            {
                new SearchSuggester("sg", "Name", "Brand", "Category")
            }
        };

        await _indexClient.CreateOrUpdateIndexAsync(definition);
    }

    public async Task DeleteIndexAsync()
    {
        await _indexClient.DeleteIndexAsync(_indexName, cancellationToken: default);
    }

    public async Task UploadDocumentsAsync(IList<Product> products)
    {
        var batch = IndexDocumentsBatch.Upload(products);
        await _searchClient.IndexDocumentsAsync(batch);
    }

    public async Task<SearchResponse> SearchAsync(SearchRequest request)
    {
        var query = string.IsNullOrWhiteSpace(request.Q) ? "*" : request.Q;

        var filterParts = new List<string>();
        if (!string.IsNullOrWhiteSpace(request.Category))
            filterParts.Add($"Category eq '{EscapeODataString(request.Category)}'");
        if (!string.IsNullOrWhiteSpace(request.Brand))
            filterParts.Add($"Brand eq '{EscapeODataString(request.Brand)}'");
        if (request.MinPrice.HasValue)
            filterParts.Add($"Price ge {request.MinPrice.Value}");
        if (request.MaxPrice.HasValue)
            filterParts.Add($"Price le {request.MaxPrice.Value}");
        if (request.InStock.HasValue)
            filterParts.Add($"InStock eq {request.InStock.Value.ToString().ToLower()}");

        var options = new SearchOptions
        {
            Filter = filterParts.Count > 0 ? string.Join(" and ", filterParts) : null,
            Skip = (request.Page - 1) * request.PageSize,
            Size = request.PageSize,
            IncludeTotalCount = true,
        };

        if (!string.IsNullOrWhiteSpace(request.OrderBy))
            options.OrderBy.Add(request.OrderBy);

        options.Facets.Add("Category,count:20");
        options.Facets.Add("Brand,count:20");
        options.Facets.Add("Rating,count:10");

        var result = await _searchClient.SearchAsync<Product>(query, options);

        var response = new SearchResponse
        {
            TotalCount = result.Value.TotalCount ?? 0
        };

        await foreach (var r in result.Value.GetResultsAsync())
        {
            response.Results.Add(new ProductResult
            {
                Score = r.Score,
                Document = r.Document
            });
        }

        if (result.Value.Facets != null)
        {
            foreach (var facet in result.Value.Facets)
            {
                response.Facets[facet.Key] = facet.Value
                    .Select(f => new FacetValue
                    {
                        Value = f.Value?.ToString() ?? string.Empty,
                        Count = f.Count ?? 0
                    })
                    .ToList();
            }
        }

        return response;
    }

    public async Task<Product?> GetDocumentAsync(string id)
    {
        try
        {
            var result = await _searchClient.GetDocumentAsync<Product>(id);
            return result.Value;
        }
        catch (RequestFailedException ex) when (ex.Status == 404)
        {
            return null;
        }
    }

    public async Task DeleteDocumentAsync(string id)
    {
        var batch = IndexDocumentsBatch.Delete("Id", new[] { id });
        await _searchClient.IndexDocumentsAsync(batch);
    }

    private static string EscapeODataString(string value) =>
        value.Replace("'", "''");
}
