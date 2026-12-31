using global::Azure;
using global::Azure.Search.Documents;
using global::Azure.Search.Documents.Indexes;
using global::Azure.Search.Documents.Indexes.Models;
using global::Azure.Search.Documents.Models;
using global::Azure.Storage.Blobs;
using global::Azure.Storage.Blobs.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using GmailRagAssistant.Core.Configuration;
using GmailRagAssistant.Core.Data;
using GmailRagAssistant.Core.Llm;
using GmailRagAssistant.McpServer.Documents;

namespace GmailRagAssistant.McpServer.Azure;

public sealed class AzureRagService : IAzureRagService
{
    private const string VectorProfileName = "gmail-rag-vector-profile";
    private const string VectorAlgorithmName = "gmail-rag-hnsw";

    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
        { ".png", ".jpg", ".jpeg", ".gif", ".webp", ".bmp" };

    // Must match the embedding model's output size (Gemini:EmbeddingDimensions). The search index
    // vector field is created with this dimension; a mismatch makes indexing/search fail.
    private readonly int _embeddingDimensions;

    private readonly AzureStorageOptions _storageOptions;
    private readonly AzureSearchOptions _searchOptions;
    private readonly RagOptions _ragOptions;
    private readonly IDocumentRepository _documentRepository;
    private readonly ILlmRouter _llmRouter;
    private readonly ILogger<AzureRagService> _logger;

    private readonly BlobContainerClient _blobContainerClient;
    private readonly SearchIndexClient _searchIndexClient;
    private readonly SearchClient _searchClient;
    private bool _indexEnsured;

    public AzureRagService(
        IOptions<AzureStorageOptions> storageOptions,
        IOptions<AzureSearchOptions> searchOptions,
        IOptions<RagOptions> ragOptions,
        IOptions<GeminiOptions> geminiOptions,
        IDocumentRepository documentRepository,
        ILlmRouter llmRouter,
        ILogger<AzureRagService> logger)
    {
        _storageOptions = storageOptions.Value;
        _searchOptions = searchOptions.Value;
        _ragOptions = ragOptions.Value;
        _embeddingDimensions = geminiOptions.Value.EmbeddingDimensions;
        _documentRepository = documentRepository;
        _llmRouter = llmRouter;
        _logger = logger;

        _blobContainerClient = new BlobContainerClient(_storageOptions.ConnectionString, _storageOptions.ContainerName);

        var searchCredential = new AzureKeyCredential(_searchOptions.ApiKey);
        var searchEndpoint = new Uri(_searchOptions.Endpoint);
        _searchIndexClient = new SearchIndexClient(searchEndpoint, searchCredential);
        _searchClient = new SearchClient(searchEndpoint, _searchOptions.IndexName, searchCredential);
    }

    public async Task<DocumentSummary> UploadDocumentAsync(string fileName, Stream content, CancellationToken cancellationToken = default)
    {
        await _blobContainerClient.CreateIfNotExistsAsync(cancellationToken: cancellationToken);

        var documentId = Guid.NewGuid().ToString("n");
        var blobClient = _blobContainerClient.GetBlobClient($"{documentId}/{fileName}");

        content.Position = 0;
        await blobClient.UploadAsync(content, overwrite: true, cancellationToken);

        var sourceType = ClassifySourceType(fileName);
        var uploadedAt = DateTimeOffset.UtcNow;

        await _documentRepository.AddDocumentAsync(new DocumentRecord
        {
            DocumentId = documentId,
            SourceName = fileName,
            SourceType = sourceType,
            UploadedAt = uploadedAt
        }, cancellationToken);

        if (DocumentTextExtractor.IsSupported(fileName))
        {
            await IndexDocumentTextAsync(documentId, fileName, content, cancellationToken);
        }
        else
        {
            _logger.LogInformation("'{FileName}' is a {SourceType} file; stored in Blob Storage but not indexed for RAG.", fileName, sourceType);
        }

        return new DocumentSummary(documentId, fileName, sourceType, uploadedAt);
    }

    public async Task<IReadOnlyList<DocumentSummary>> ListDocumentsAsync(CancellationToken cancellationToken = default)
    {
        var documents = await _documentRepository.GetAllAsync(cancellationToken);
        return documents.Select(d => new DocumentSummary(d.DocumentId, d.SourceName, d.SourceType, d.UploadedAt)).ToList();
    }

    public async Task DeleteDocumentAsync(string documentId, CancellationToken cancellationToken = default)
    {
        var chunkVectorIds = await _documentRepository.GetChunkVectorIdsAsync(documentId, cancellationToken);
        if (chunkVectorIds.Count > 0)
        {
            await _searchClient.DeleteDocumentsAsync("id", chunkVectorIds, cancellationToken: cancellationToken);
        }

        await foreach (var blob in _blobContainerClient.GetBlobsAsync(BlobTraits.None, BlobStates.None, prefix: $"{documentId}/", cancellationToken: cancellationToken))
        {
            await _blobContainerClient.DeleteBlobIfExistsAsync(blob.Name, cancellationToken: cancellationToken);
        }

        await _documentRepository.DeleteDocumentAsync(documentId, cancellationToken);
    }

    public async Task<IReadOnlyList<SearchResultChunk>> SearchDocumentsAsync(string query, int topK, CancellationToken cancellationToken = default)
    {
        await EnsureIndexExistsAsync(cancellationToken);

        var queryVector = await _llmRouter.EmbedAsync(query, cancellationToken);

        var searchOptions = new SearchOptions
        {
            VectorSearch = new()
            {
                Queries = { new VectorizedQuery(queryVector) { KNearestNeighborsCount = topK, Fields = { "contentVector" } } }
            },
            Size = topK
        };

        var response = await _searchClient.SearchAsync<AzureSearchChunkDocument>(searchOptions, cancellationToken);

        var results = new List<SearchResultChunk>();
        await foreach (var result in response.Value.GetResultsAsync())
        {
            results.Add(new SearchResultChunk(result.Document.SourceName, result.Document.DocumentId, result.Document.Content, result.Score ?? 0));
        }
        return results;
    }

    private async Task IndexDocumentTextAsync(string documentId, string fileName, Stream content, CancellationToken cancellationToken)
    {
        await EnsureIndexExistsAsync(cancellationToken);

        content.Position = 0;
        var text = DocumentTextExtractor.ExtractText(fileName, content);
        var chunks = TextChunker.Chunk(text, _ragOptions.ChunkSizeTokens, _ragOptions.ChunkOverlapTokens);

        var searchDocs = new List<AzureSearchChunkDocument>();
        var chunkRecords = new List<DocumentChunkRecord>();

        for (var i = 0; i < chunks.Count; i++)
        {
            var vectorId = $"{documentId}_{i}";
            var embedding = await _llmRouter.EmbedAsync(chunks[i], cancellationToken);

            searchDocs.Add(new AzureSearchChunkDocument
            {
                Id = vectorId,
                DocumentId = documentId,
                SourceName = fileName,
                Content = chunks[i],
                ContentVector = embedding
            });

            chunkRecords.Add(new DocumentChunkRecord
            {
                ChunkId = Guid.NewGuid().ToString("n"),
                DocumentId = documentId,
                ChunkIndex = i,
                SearchIndexVectorId = vectorId
            });
        }

        if (searchDocs.Count > 0)
        {
            await _searchClient.MergeOrUploadDocumentsAsync(searchDocs, cancellationToken: cancellationToken);
            await _documentRepository.AddChunksAsync(chunkRecords, cancellationToken);
        }
    }

    private async Task EnsureIndexExistsAsync(CancellationToken cancellationToken)
    {
        if (_indexEnsured) return;

        var index = new SearchIndex(_searchOptions.IndexName)
        {
            Fields =
            {
                new SimpleField("id", SearchFieldDataType.String) { IsKey = true, IsFilterable = true },
                new SimpleField("documentId", SearchFieldDataType.String) { IsFilterable = true },
                new SearchableField("sourceName") { IsFilterable = true },
                new SearchableField("content"),
                new VectorSearchField("contentVector", _embeddingDimensions, VectorProfileName)
            },
            VectorSearch = new()
            {
                Profiles = { new VectorSearchProfile(VectorProfileName, VectorAlgorithmName) },
                Algorithms = { new HnswAlgorithmConfiguration(VectorAlgorithmName) }
            }
        };

        await _searchIndexClient.CreateOrUpdateIndexAsync(index, cancellationToken: cancellationToken);
        _indexEnsured = true;
    }

    private static string ClassifySourceType(string fileName)
    {
        var extension = Path.GetExtension(fileName);
        if (ImageExtensions.Contains(extension)) return "image";
        return DocumentTextExtractor.GetSourceType(fileName) switch
        {
            "unsupported" => "other",
            var t => t
        };
    }
}
