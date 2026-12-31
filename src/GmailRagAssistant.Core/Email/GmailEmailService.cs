using Google.Apis.Auth.OAuth2;
using Google.Apis.Gmail.v1;
using Google.Apis.Gmail.v1.Data;
using Google.Apis.Services;
using Google.Apis.Util.Store;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using GmailRagAssistant.Core.Configuration;
using GmailRagAssistant.Core.Data;

namespace GmailRagAssistant.Core.Email;

public sealed class GmailEmailService : IEmailService
{
    private const string ApplicationName = "GmailRagAssistant";

    // Deliberately excludes GmailService.Scope.GmailSend / GmailModify(-with-send) / MailGoogleCom.
    // Readonly + Compose is enough to list/read messages and create (never send) drafts, and
    // enforces the "never auto-send" invariant at the OAuth consent level, not just in code.
    private static readonly string[] Scopes = [GmailService.Scope.GmailReadonly, GmailService.Scope.GmailCompose];

    private readonly GoogleOptions _googleOptions;
    private readonly EmailOptions _emailOptions;
    private readonly string _tokenStorePath;
    private readonly IEmailRepository _emailRepository;
    private readonly ILogger<GmailEmailService> _logger;

    private GmailService? _gmailService;

    public GmailEmailService(
        IOptions<GoogleOptions> googleOptions,
        IOptions<EmailOptions> emailOptions,
        string tokenStorePath,
        IEmailRepository emailRepository,
        ILogger<GmailEmailService> logger)
    {
        _googleOptions = googleOptions.Value;
        _emailOptions = emailOptions.Value;
        _tokenStorePath = tokenStorePath;
        _emailRepository = emailRepository;
        _logger = logger;
    }

    public async Task<IReadOnlyList<EmailRecord>> RefreshLatestMessagesAsync(CancellationToken cancellationToken = default)
    {
        var gmail = await GetGmailServiceAsync(cancellationToken);

        var listRequest = gmail.Users.Messages.List("me");
        listRequest.MaxResults = _emailOptions.MaxMessages;
        var listResponse = await listRequest.ExecuteAsync(cancellationToken);

        var records = new List<EmailRecord>();
        var syncedAt = DateTimeOffset.UtcNow;

        foreach (var summary in listResponse.Messages ?? [])
        {
            var getRequest = gmail.Users.Messages.Get("me", summary.Id);
            getRequest.Format = UsersResource.MessagesResource.GetRequest.FormatEnum.Full;
            var message = await getRequest.ExecuteAsync(cancellationToken);

            records.Add(ToEmailRecord(message, syncedAt));
        }

        await _emailRepository.ReplaceSnapshotAsync(records, cancellationToken);
        _logger.LogInformation("Refreshed {Count} messages from Gmail.", records.Count);
        return records;
    }

    public async Task<string> CreateDraftAsync(string originalMessageId, string replyBody, CancellationToken cancellationToken = default)
    {
        var gmail = await GetGmailServiceAsync(cancellationToken);

        var original = await gmail.Users.Messages.Get("me", originalMessageId).ExecuteAsync(cancellationToken);
        var replyTo = GmailMimeHelper.GetHeader(original.Payload, "From") ?? throw new InvalidOperationException("Original message has no From header.");
        var subject = GmailMimeHelper.GetHeader(original.Payload, "Subject") ?? string.Empty;
        var rfc822MessageId = GmailMimeHelper.GetHeader(original.Payload, "Message-ID");

        var raw = GmailMimeHelper.BuildRawReply(replyTo, subject, rfc822MessageId, replyBody);

        var draft = new Draft
        {
            Message = new Message
            {
                Raw = raw,
                ThreadId = original.ThreadId
            }
        };

        // The only Gmail write call in this codebase. Never call Drafts.Send or Messages.Send.
        var created = await gmail.Users.Drafts.Create(draft, "me").ExecuteAsync(cancellationToken);

        await _emailRepository.UpdateDraftAsync(originalMessageId, created.Id, replyBody, cancellationToken);
        _logger.LogInformation("Created Gmail draft {DraftId} for message {MessageId} (not sent).", created.Id, originalMessageId);

        return created.Id;
    }

    private async Task<GmailService> GetGmailServiceAsync(CancellationToken cancellationToken)
    {
        if (_gmailService is not null) return _gmailService;

        var secrets = new ClientSecrets
        {
            ClientId = _googleOptions.ClientId,
            ClientSecret = _googleOptions.ClientSecret
        };

        var credential = await GoogleWebAuthorizationBroker.AuthorizeAsync(
            secrets,
            Scopes,
            "user",
            cancellationToken,
            new FileDataStore(_tokenStorePath, fullPath: true));

        _gmailService = new GmailService(new BaseClientService.Initializer
        {
            HttpClientInitializer = credential,
            ApplicationName = ApplicationName
        });

        return _gmailService;
    }

    private static EmailRecord ToEmailRecord(Message message, DateTimeOffset syncedAt) => new()
    {
        MessageId = message.Id,
        ThreadId = message.ThreadId,
        Sender = GmailMimeHelper.GetHeader(message.Payload, "From") ?? "(unknown sender)",
        Subject = GmailMimeHelper.GetHeader(message.Payload, "Subject") ?? "(no subject)",
        ReceivedAt = message.InternalDate.HasValue
            ? DateTimeOffset.FromUnixTimeMilliseconds(message.InternalDate.Value)
            : DateTimeOffset.UtcNow,
        Body = GmailMimeHelper.ExtractPlainTextBody(message.Payload),
        SyncedAt = syncedAt
    };
}
