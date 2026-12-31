using GmailRagAssistant.Core.Data;

namespace GmailRagAssistant.Core.Email;

/// <summary>
/// Thin Gmail API wrapper: authentication, reading messages, and creating drafts. Contains no
/// LLM calls or prompt logic — that lives in the email agents. The only Gmail write operation
/// this interface exposes is draft creation; nothing here can send an email.
/// </summary>
public interface IEmailService
{
    /// <summary>Fetches the latest N messages from Gmail (N from EmailOptions.MaxMessages) and refreshes the local SQLite snapshot.</summary>
    Task<IReadOnlyList<EmailRecord>> RefreshLatestMessagesAsync(CancellationToken cancellationToken = default);

    /// <summary>Creates a Gmail draft (never sends it) threaded to the given message, and records the draft locally.</summary>
    Task<string> CreateDraftAsync(string originalMessageId, string replyBody, CancellationToken cancellationToken = default);
}
