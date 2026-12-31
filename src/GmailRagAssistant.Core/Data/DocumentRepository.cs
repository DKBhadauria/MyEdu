using Microsoft.Data.Sqlite;

namespace GmailRagAssistant.Core.Data;

public sealed class DocumentRepository : IDocumentRepository
{
    private readonly SqliteConnectionFactory _connectionFactory;

    public DocumentRepository(SqliteConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task AddDocumentAsync(DocumentRecord document, CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO Documents (DocumentId, SourceName, SourceType, UploadedAt)
            VALUES ($documentId, $sourceName, $sourceType, $uploadedAt)
            """;
        command.Parameters.AddWithValue("$documentId", document.DocumentId);
        command.Parameters.AddWithValue("$sourceName", document.SourceName);
        command.Parameters.AddWithValue("$sourceType", document.SourceType);
        command.Parameters.AddWithValue("$uploadedAt", document.UploadedAt.ToString("O"));
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task AddChunksAsync(IReadOnlyList<DocumentChunkRecord> chunks, CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenAsync(cancellationToken);
        await using var transaction = connection.BeginTransaction();

        foreach (var chunk in chunks)
        {
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                INSERT INTO DocumentChunks (ChunkId, DocumentId, ChunkIndex, SearchIndexVectorId)
                VALUES ($chunkId, $documentId, $chunkIndex, $vectorId)
                """;
            command.Parameters.AddWithValue("$chunkId", chunk.ChunkId);
            command.Parameters.AddWithValue("$documentId", chunk.DocumentId);
            command.Parameters.AddWithValue("$chunkIndex", chunk.ChunkIndex);
            command.Parameters.AddWithValue("$vectorId", chunk.SearchIndexVectorId);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<DocumentRecord>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT * FROM Documents ORDER BY UploadedAt DESC";
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var results = new List<DocumentRecord>();
        while (await reader.ReadAsync(cancellationToken))
        {
            results.Add(new DocumentRecord
            {
                DocumentId = reader.GetString(reader.GetOrdinal("DocumentId")),
                SourceName = reader.GetString(reader.GetOrdinal("SourceName")),
                SourceType = reader.GetString(reader.GetOrdinal("SourceType")),
                UploadedAt = DateTimeOffset.Parse(reader.GetString(reader.GetOrdinal("UploadedAt")))
            });
        }
        return results;
    }

    public async Task<IReadOnlyList<string>> GetChunkVectorIdsAsync(string documentId, CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT SearchIndexVectorId FROM DocumentChunks WHERE DocumentId = $documentId";
        command.Parameters.AddWithValue("$documentId", documentId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var results = new List<string>();
        while (await reader.ReadAsync(cancellationToken))
        {
            results.Add(reader.GetString(0));
        }
        return results;
    }

    public async Task DeleteDocumentAsync(string documentId, CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM Documents WHERE DocumentId = $documentId";
        command.Parameters.AddWithValue("$documentId", documentId);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
