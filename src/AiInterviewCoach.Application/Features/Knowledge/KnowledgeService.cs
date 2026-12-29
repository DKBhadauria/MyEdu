using System.Security.Cryptography;
using System.Text;
using AiInterviewCoach.Application.Common;
using AiInterviewCoach.Application.Common.Interfaces;
using AiInterviewCoach.Application.Features.Questions.Services;
using AiInterviewCoach.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AiInterviewCoach.Application.Features.Knowledge;

/// <summary>
/// Document pipeline: validate -> extract -> chunk -> metadata -> embed -> vector store. The primary database holds the
/// authoritative chunk text and ownership; the vector store only holds vectors + metadata.
/// </summary>
public sealed class KnowledgeService
{
    public const string SystemOwner = "system";
    private static readonly string[] AllowedExtensions = [".pdf", ".docx", ".txt", ".md"];

    private readonly IAppDbContext _db;
    private readonly IDocumentParserService _parser;
    private readonly IEmbeddingService _embeddings;
    private readonly IVectorStore _vectors;
    private readonly RagOptions _options;
    private readonly ILogger<KnowledgeService> _logger;

    public KnowledgeService(IAppDbContext db, IDocumentParserService parser, IEmbeddingService embeddings, IVectorStore vectors,
        IOptions<RagOptions> options, ILogger<KnowledgeService> logger)
    {
        _db = db;
        _parser = parser;
        _embeddings = embeddings;
        _vectors = vectors;
        _options = options.Value;
        _logger = logger;
    }

    public static string OwnerKey(Guid? ownerCandidateId) => ownerCandidateId?.ToString("D") ?? SystemOwner;

    public async Task<IngestResultDto> UploadAsync(Guid candidateId, string fileName, string contentType, long length, Stream content,
        string? technology, string? sourceUrl, CancellationToken ct = default)
    {
        var ext = Path.GetExtension(fileName ?? string.Empty).ToLowerInvariant();
        if (!AllowedExtensions.Contains(ext)) throw new KnowledgeValidationException("Unsupported file type. Supported: PDF, DOCX, TXT, MD.");
        if (length <= 0) throw new KnowledgeValidationException("The file is empty.");
        if (length > _options.MaxFileBytes) throw new KnowledgeValidationException($"The file is too large (max {_options.MaxFileBytes / (1024 * 1024)} MB).");
        if (!string.IsNullOrWhiteSpace(sourceUrl) && !(Uri.TryCreate(sourceUrl, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https"))
            throw new KnowledgeValidationException("Source URL must be an absolute http(s) URL.");

        // Read into memory with a hard cap (do not trust the declared length).
        using var ms = new MemoryStream();
        var buffer = new byte[81920]; int read;
        while ((read = await content.ReadAsync(buffer, ct)) > 0)
        {
            ms.Write(buffer, 0, read);
            if (ms.Length > _options.MaxFileBytes) throw new KnowledgeValidationException("The file is too large.");
        }
        if (ms.Length == 0) throw new KnowledgeValidationException("The file is empty.");

        ms.Position = 0;
        var pages = await ExtractAsync(ms, ext, contentType, fileName!, ct);
        return await IndexAsync(candidateId, fileName!, Path.GetFileNameWithoutExtension(fileName!), technology, sourceUrl, pages, ct);
    }

    /// <summary>Indexes already-extracted text (used for built-in documents). ownerCandidateId == null creates a system document.</summary>
    public async Task<IngestResultDto> IndexAsync(Guid? ownerCandidateId, string fileName, string title, string? technology, string? sourceUrl,
        IReadOnlyList<(int? Page, string Text)> pages, CancellationToken ct = default)
    {
        var all = string.Join("\n", pages.Select(p => p.Text));
        if (string.IsNullOrWhiteSpace(all)) throw new KnowledgeValidationException("No text could be extracted from the document.");

        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(all)));
        var ownerId = ownerCandidateId;

        // Idempotent: the same content for the same owner is not embedded twice.
        var existing = await _db.KnowledgeDocuments.Include(d => d.Chunks)
            .FirstOrDefaultAsync(d => d.OwnerCandidateId == ownerId && d.ContentHash == hash, ct);
        if (existing is not null) return new IngestResultDto(ToDto(existing), true, 0);

        if (ownerId is not null)
        {
            var count = await _db.KnowledgeDocuments.CountAsync(d => d.OwnerCandidateId == ownerId, ct);
            if (count >= _options.MaxDocumentsPerCandidate)
                throw new KnowledgeValidationException($"Document limit reached ({_options.MaxDocumentsPerCandidate}). Delete a document first.");
        }

        var tech = string.IsNullOrWhiteSpace(technology) ? DetectTechnology(title, all) : TechnologyNormalizer.Normalize(technology) ?? technology.Trim();
        var doc = new KnowledgeDocument(ownerId, fileName, title, tech, sourceUrl, hash);

        // Untrusted content: drop chunks that try to instruct the model.
        var skipped = 0;
        var index = 0;
        foreach (var c in TextChunker.Chunk(pages))
        {
            if (PromptInjectionGuard.IsSuspicious(c.Text)) { skipped++; continue; }
            if (index >= _options.MaxChunksPerDocument) throw new KnowledgeValidationException($"The document is too large (max {_options.MaxChunksPerDocument} chunks).");
            doc.AddChunk(index++, c.Text, c.PageNumber, c.Section, DetectTechnology(c.Section ?? string.Empty, c.Text) ?? tech);
        }
        if (doc.ChunkCount == 0) throw new KnowledgeValidationException("No usable text was found in the document.");

        // Embed + store vectors first; only then commit to the primary DB, so a vector failure leaves no half-indexed document.
        await EmbedAndStoreAsync(doc, ct);
        try
        {
            _db.KnowledgeDocuments.Add(doc);
            await _db.SaveChangesAsync(ct);
        }
        catch
        {
            await SafeDeleteVectorsAsync(doc.Id);
            throw;
        }

        _logger.LogInformation("Indexed knowledge document {DocumentId} with {Chunks} chunks ({Skipped} skipped).", doc.Id, doc.ChunkCount, skipped);
        return new IngestResultDto(ToDto(doc), false, skipped);
    }

    public async Task<IReadOnlyList<KnowledgeDocumentDto>> ListAsync(Guid candidateId, CancellationToken ct = default) =>
        (await _db.KnowledgeDocuments.AsNoTracking()
            .Where(d => d.OwnerCandidateId == null || d.OwnerCandidateId == candidateId).ToListAsync(ct))
        .OrderByDescending(d => d.IsSystem).ThenBy(d => d.Title, StringComparer.OrdinalIgnoreCase).Select(ToDto).ToList();

    /// <summary>Deletes a candidate's own document. System documents and other candidates' documents are "not found".</summary>
    public async Task<bool> DeleteAsync(Guid candidateId, Guid documentId, CancellationToken ct = default)
    {
        var doc = await _db.KnowledgeDocuments.FirstOrDefaultAsync(d => d.Id == documentId && d.OwnerCandidateId == candidateId, ct);
        if (doc is null) return false;
        await _vectors.DeleteByDocumentAsync(doc.Id, ct);
        _db.KnowledgeDocuments.Remove(doc);
        await _db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>Rebuilds vectors for every document from the primary database (volatile stores lose vectors on restart).</summary>
    public async Task ReindexMissingAsync(CancellationToken ct = default)
    {
        var docs = await _db.KnowledgeDocuments.Include(d => d.Chunks).ToListAsync(ct);
        foreach (var doc in docs)
        {
            if (await _vectors.HasDocumentAsync(doc.Id, ct)) continue;
            await EmbedAndStoreAsync(doc, ct);
            _logger.LogInformation("Re-indexed knowledge document {DocumentId} into {Store}.", doc.Id, _vectors.Name);
        }
    }

    // ───── helpers ─────

    private async Task EmbedAndStoreAsync(KnowledgeDocument doc, CancellationToken ct)
    {
        var chunks = doc.Chunks.OrderBy(c => c.ChunkIndex).ToList();
        var owner = OwnerKey(doc.OwnerCandidateId);
        for (var i = 0; i < chunks.Count; i += _options.EmbeddingBatchSize)
        {
            var batch = chunks.Skip(i).Take(_options.EmbeddingBatchSize).ToList();
            var vectors = await _embeddings.EmbedAsync(batch.Select(c => c.Text).ToList(), ct);
            if (vectors.Count != batch.Count) throw new InvalidOperationException("Embedding service returned an unexpected number of vectors.");

            await _vectors.UpsertAsync(batch.Select((c, k) => new VectorPoint(c.Id, vectors[k],
                new VectorPayload(doc.Id, doc.Title, c.PageNumber, c.Section, c.Technology, c.Id, doc.SourceUrl, owner))).ToList(), ct);
        }
    }

    private async Task SafeDeleteVectorsAsync(Guid documentId)
    {
        try { await _vectors.DeleteByDocumentAsync(documentId); }
        catch (Exception ex) { _logger.LogWarning(ex, "Failed to clean up vectors for {DocumentId}.", documentId); }
    }

    private async Task<IReadOnlyList<(int? Page, string Text)>> ExtractAsync(Stream stream, string ext, string contentType, string fileName, CancellationToken ct)
    {
        try
        {
            if (ext is ".txt" or ".md")
            {
                using var reader = new StreamReader(stream, new UTF8Encoding(false, throwOnInvalidBytes: true), leaveOpen: true);
                return [(null, await reader.ReadToEndAsync(ct))];
            }
            var pages = await _parser.ExtractPagesAsync(stream, contentType, fileName, ct);
            return pages.Select((t, i) => ((int?)(i + 1), t)).ToList();
        }
        catch (DecoderFallbackException) { throw new KnowledgeValidationException("The text file is not valid UTF-8."); }
        catch (NotSupportedException ex) { throw new KnowledgeValidationException(ex.Message); }
        catch (InvalidOperationException ex) { throw new KnowledgeValidationException(ex.Message); }
    }

    /// <summary>Best-effort technology tag from a title/section and the first part of the content.</summary>
    public static string? DetectTechnology(string heading, string text)
    {
        var fromHeading = TechnologyNormalizer.Normalize(heading);
        if (fromHeading is not null) return fromHeading;

        var sample = text.Length > 600 ? text[..600] : text;
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var word in System.Text.RegularExpressions.Regex.Split(sample, @"[^\w#.+]+"))
        {
            if (word.Length < 2) continue;
            var t = TechnologyNormalizer.Normalize(word);
            if (t is not null) counts[t] = counts.GetValueOrDefault(t) + 1;
        }
        return counts.Count == 0 ? null : counts.OrderByDescending(c => c.Value).ThenBy(c => c.Key, StringComparer.Ordinal).First().Key;
    }

    private static KnowledgeDocumentDto ToDto(KnowledgeDocument d) =>
        new(d.Id, d.Title, d.FileName, d.Technology, d.SourceUrl, d.IsSystem, d.ChunkCount, d.IndexedAt);
}
