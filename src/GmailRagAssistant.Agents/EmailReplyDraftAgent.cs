using Microsoft.Extensions.Logging;
using GmailRagAssistant.Core.Data;
using GmailRagAssistant.Core.Email;
using GmailRagAssistant.Core.Llm;
using GmailRagAssistant.Core.Prompts;

namespace GmailRagAssistant.Agents;

public interface IEmailReplyDraftAgent
{
    /// <summary>
    /// Writes reply text for every action-required email that doesn't have a draft yet, using
    /// Prompts/email_reply_draft.md, then creates a Gmail Draft (never sends it) via IEmailService.
    /// </summary>
    Task DraftPendingRepliesAsync(CancellationToken cancellationToken = default);
}

public sealed class EmailReplyDraftAgent : IEmailReplyDraftAgent
{
    private const string PromptName = "email_reply_draft";

    private readonly IEmailRepository _emailRepository;
    private readonly IEmailService _emailService;
    private readonly ILlmRouter _llmRouter;
    private readonly IPromptTemplateLoader _promptLoader;
    private readonly ILogger<EmailReplyDraftAgent> _logger;

    public EmailReplyDraftAgent(
        IEmailRepository emailRepository,
        IEmailService emailService,
        ILlmRouter llmRouter,
        IPromptTemplateLoader promptLoader,
        ILogger<EmailReplyDraftAgent> logger)
    {
        _emailRepository = emailRepository;
        _emailService = emailService;
        _llmRouter = llmRouter;
        _promptLoader = promptLoader;
        _logger = logger;
    }

    public async Task DraftPendingRepliesAsync(CancellationToken cancellationToken = default)
    {
        var pending = await _emailRepository.GetPendingRepliesAsync(cancellationToken);

        foreach (var email in pending.Where(e => string.IsNullOrEmpty(e.DraftId)))
        {
            var variables = new Dictionary<string, string>
            {
                ["sender"] = email.Sender,
                ["subject"] = email.Subject,
                ["reason"] = email.Reason ?? string.Empty,
                ["emailBody"] = email.Body
            };

            var prompt = await _promptLoader.RenderAsync(PromptName, variables, cancellationToken);

            try
            {
                var replyText = await _llmRouter.CompleteAsync(prompt, cancellationToken);
                await _emailService.CreateDraftAsync(email.MessageId, replyText, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to draft a reply for email {MessageId}.", email.MessageId);
            }
        }
    }
}
