using AzureAISearch.Api.Models;

namespace AzureAISearch.Api.Services;

public interface ISearchService
{
    Task CreateIndexAsync();
    Task DeleteIndexAsync();
    Task UploadDocumentsAsync(IList<Product> products);
    Task<SearchResponse> SearchAsync(SearchRequest request);
    Task<Product?> GetDocumentAsync(string id);
    Task DeleteDocumentAsync(string id);
}
