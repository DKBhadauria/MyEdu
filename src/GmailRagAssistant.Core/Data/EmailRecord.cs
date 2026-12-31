namespace GmailRagAssistant.Core.Data;

public sealed class EmailRecord
{
    public required string MessageId { get; init; }
    public required string ThreadId { get; init; }
    public required string Sender { get; init; }
    public required string Subject { get; init; }
    public required DateTimeOffset ReceivedAt { get; init; }
    public required string Body { get; init; }

    public bool? NeedsReply { get; set; }
    public string? Reason { get; set; }
    public string? Priority { get; set; }
    public string? DraftId { get; set; }
    public string? DraftText { get; set; }

    public required DateTimeOffset SyncedAt { get; init; }
}

public sealed class DocumentRecord
{
    public required string DocumentId { get; init; }
    public required string SourceName { get; init; }
    public required string SourceType { get; init; }
    public required DateTimeOffset UploadedAt { get; init; }
}

public sealed class DocumentChunkRecord
{
    public required string ChunkId { get; init; }
    public required string DocumentId { get; init; }
    public required int ChunkIndex { get; init; }
    public required string SearchIndexVectorId { get; init; }
}
