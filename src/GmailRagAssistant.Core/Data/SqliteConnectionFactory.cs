using Microsoft.Data.Sqlite;

namespace GmailRagAssistant.Core.Data;

/// <summary>
/// Owns the SQLite connection string and creates the schema on first use. Kept deliberately
/// simple (raw Microsoft.Data.Sqlite, no ORM) since the local cache is small and single-user.
/// </summary>
public sealed class SqliteConnectionFactory
{
    private readonly string _connectionString;
    private bool _initialized;
    private readonly SemaphoreSlim _initLock = new(1, 1);

    public SqliteConnectionFactory(string dbPath)
    {
        _connectionString = new SqliteConnectionStringBuilder { DataSource = dbPath }.ConnectionString;
    }

    public async Task<SqliteConnection> OpenAsync(CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using (var pragma = connection.CreateCommand())
        {
            pragma.CommandText = "PRAGMA foreign_keys = ON;";
            await pragma.ExecuteNonQueryAsync(cancellationToken);
        }

        return connection;
    }

    private async Task EnsureInitializedAsync(CancellationToken cancellationToken)
    {
        if (_initialized) return;

        await _initLock.WaitAsync(cancellationToken);
        try
        {
            if (_initialized) return;

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);
            await using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE IF NOT EXISTS Emails (
                    MessageId TEXT PRIMARY KEY,
                    ThreadId TEXT NOT NULL,
                    Sender TEXT NOT NULL,
                    Subject TEXT NOT NULL,
                    ReceivedAt TEXT NOT NULL,
                    Body TEXT NOT NULL,
                    NeedsReply INTEGER NULL,
                    Reason TEXT NULL,
                    Priority TEXT NULL,
                    DraftId TEXT NULL,
                    DraftText TEXT NULL,
                    SyncedAt TEXT NOT NULL
                );

                CREATE TABLE IF NOT EXISTS Documents (
                    DocumentId TEXT PRIMARY KEY,
                    SourceName TEXT NOT NULL,
                    SourceType TEXT NOT NULL,
                    UploadedAt TEXT NOT NULL
                );

                CREATE TABLE IF NOT EXISTS DocumentChunks (
                    ChunkId TEXT PRIMARY KEY,
                    DocumentId TEXT NOT NULL REFERENCES Documents(DocumentId) ON DELETE CASCADE,
                    ChunkIndex INTEGER NOT NULL,
                    SearchIndexVectorId TEXT NOT NULL
                );
                """;
            await command.ExecuteNonQueryAsync(cancellationToken);

            _initialized = true;
        }
        finally
        {
            _initLock.Release();
        }
    }
}
