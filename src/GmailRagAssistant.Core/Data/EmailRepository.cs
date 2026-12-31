using Microsoft.Data.Sqlite;

namespace GmailRagAssistant.Core.Data;

public sealed class EmailRepository : IEmailRepository
{
    private readonly SqliteConnectionFactory _connectionFactory;

    public EmailRepository(SqliteConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task ReplaceSnapshotAsync(IReadOnlyList<EmailRecord> emails, CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenAsync(cancellationToken);
        await using var transaction = connection.BeginTransaction();

        await using (var clear = connection.CreateCommand())
        {
            clear.Transaction = transaction;
            clear.CommandText = "DELETE FROM Emails";
            await clear.ExecuteNonQueryAsync(cancellationToken);
        }

        foreach (var email in emails)
        {
            await using var insert = connection.CreateCommand();
            insert.Transaction = transaction;
            insert.CommandText = """
                INSERT INTO Emails (MessageId, ThreadId, Sender, Subject, ReceivedAt, Body, NeedsReply, Reason, Priority, DraftId, DraftText, SyncedAt)
                VALUES ($messageId, $threadId, $sender, $subject, $receivedAt, $body, $needsReply, $reason, $priority, $draftId, $draftText, $syncedAt)
                """;
            insert.Parameters.AddWithValue("$messageId", email.MessageId);
            insert.Parameters.AddWithValue("$threadId", email.ThreadId);
            insert.Parameters.AddWithValue("$sender", email.Sender);
            insert.Parameters.AddWithValue("$subject", email.Subject);
            insert.Parameters.AddWithValue("$receivedAt", email.ReceivedAt.ToString("O"));
            insert.Parameters.AddWithValue("$body", email.Body);
            insert.Parameters.AddWithValue("$needsReply", (object?)email.NeedsReply ?? DBNull.Value);
            insert.Parameters.AddWithValue("$reason", (object?)email.Reason ?? DBNull.Value);
            insert.Parameters.AddWithValue("$priority", (object?)email.Priority ?? DBNull.Value);
            insert.Parameters.AddWithValue("$draftId", (object?)email.DraftId ?? DBNull.Value);
            insert.Parameters.AddWithValue("$draftText", (object?)email.DraftText ?? DBNull.Value);
            insert.Parameters.AddWithValue("$syncedAt", email.SyncedAt.ToString("O"));
            await insert.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    public async Task UpdateClassificationAsync(string messageId, bool needsReply, string reason, string priority, CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "UPDATE Emails SET NeedsReply = $needsReply, Reason = $reason, Priority = $priority WHERE MessageId = $messageId";
        command.Parameters.AddWithValue("$needsReply", needsReply);
        command.Parameters.AddWithValue("$reason", reason);
        command.Parameters.AddWithValue("$priority", priority);
        command.Parameters.AddWithValue("$messageId", messageId);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task UpdateDraftAsync(string messageId, string draftId, string draftText, CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "UPDATE Emails SET DraftId = $draftId, DraftText = $draftText WHERE MessageId = $messageId";
        command.Parameters.AddWithValue("$draftId", draftId);
        command.Parameters.AddWithValue("$draftText", draftText);
        command.Parameters.AddWithValue("$messageId", messageId);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<EmailRecord>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT * FROM Emails ORDER BY ReceivedAt DESC";
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var results = new List<EmailRecord>();
        while (await reader.ReadAsync(cancellationToken))
        {
            results.Add(ReadEmail(reader));
        }
        return results;
    }

    public async Task<IReadOnlyList<EmailRecord>> GetPendingRepliesAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT * FROM Emails WHERE NeedsReply = 1 ORDER BY ReceivedAt DESC";
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var results = new List<EmailRecord>();
        while (await reader.ReadAsync(cancellationToken))
        {
            results.Add(ReadEmail(reader));
        }
        return results;
    }

    private static EmailRecord ReadEmail(SqliteDataReader reader) => new()
    {
        MessageId = reader.GetString(reader.GetOrdinal("MessageId")),
        ThreadId = reader.GetString(reader.GetOrdinal("ThreadId")),
        Sender = reader.GetString(reader.GetOrdinal("Sender")),
        Subject = reader.GetString(reader.GetOrdinal("Subject")),
        ReceivedAt = DateTimeOffset.Parse(reader.GetString(reader.GetOrdinal("ReceivedAt"))),
        Body = reader.GetString(reader.GetOrdinal("Body")),
        NeedsReply = reader.IsDBNull(reader.GetOrdinal("NeedsReply")) ? null : reader.GetInt64(reader.GetOrdinal("NeedsReply")) == 1,
        Reason = reader.IsDBNull(reader.GetOrdinal("Reason")) ? null : reader.GetString(reader.GetOrdinal("Reason")),
        Priority = reader.IsDBNull(reader.GetOrdinal("Priority")) ? null : reader.GetString(reader.GetOrdinal("Priority")),
        DraftId = reader.IsDBNull(reader.GetOrdinal("DraftId")) ? null : reader.GetString(reader.GetOrdinal("DraftId")),
        DraftText = reader.IsDBNull(reader.GetOrdinal("DraftText")) ? null : reader.GetString(reader.GetOrdinal("DraftText")),
        SyncedAt = DateTimeOffset.Parse(reader.GetString(reader.GetOrdinal("SyncedAt")))
    };
}
