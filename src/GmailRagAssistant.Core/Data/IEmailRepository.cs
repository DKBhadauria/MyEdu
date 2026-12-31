namespace GmailRagAssistant.Core.Data;

public interface IEmailRepository
{
    Task ReplaceSnapshotAsync(IReadOnlyList<EmailRecord> emails, CancellationToken cancellationToken = default);

    Task UpdateClassificationAsync(string messageId, bool needsReply, string reason, string priority, CancellationToken cancellationToken = default);

    Task UpdateDraftAsync(string messageId, string draftId, string draftText, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<EmailRecord>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<EmailRecord>> GetPendingRepliesAsync(CancellationToken cancellationToken = default);
}
