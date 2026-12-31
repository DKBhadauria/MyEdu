using System.Text;
using GmailRagAssistant.Core.Data;
using GmailRagAssistant.Core.Llm;
using GmailRagAssistant.Core.Prompts;

namespace GmailRagAssistant.Agents;

public interface IEmailQaAgent
{
    /// <summary>Answers an ad-hoc question against the cached email snapshot, using Prompts/email_qa.md.</summary>
    Task<string> AnswerAsync(string question, CancellationToken cancellationToken = default);
}

public sealed class EmailQaAgent : IEmailQaAgent
{
    private const string PromptName = "email_qa";

    private readonly IEmailRepository _emailRepository;
    private readonly ILlmRouter _llmRouter;
    private readonly IPromptTemplateLoader _promptLoader;

    public EmailQaAgent(IEmailRepository emailRepository, ILlmRouter llmRouter, IPromptTemplateLoader promptLoader)
    {
        _emailRepository = emailRepository;
        _llmRouter = llmRouter;
        _promptLoader = promptLoader;
    }

    public async Task<string> AnswerAsync(string question, CancellationToken cancellationToken = default)
    {
        var emails = await _emailRepository.GetAllAsync(cancellationToken);

        var snapshot = new StringBuilder();
        foreach (var email in emails)
        {
            snapshot.Append("- From: ").Append(email.Sender)
                .Append(" | Subject: ").Append(email.Subject)
                .Append(" | Date: ").Append(email.ReceivedAt.ToString("u"))
                .Append(" | Snippet: ").Append(Truncate(email.Body, 300))
                .Append('\n');
        }

        var variables = new Dictionary<string, string>
        {
            ["emailCount"] = emails.Count.ToString(),
            ["emailSnapshot"] = snapshot.Length > 0 ? snapshot.ToString() : "(no cached emails - click \"Refresh latest emails\" first)",
            ["question"] = question
        };

        var prompt = await _promptLoader.RenderAsync(PromptName, variables, cancellationToken);
        return await _llmRouter.CompleteAsync(prompt, cancellationToken);
    }

    private static string Truncate(string text, int maxLength)
        => text.Length <= maxLength ? text : text[..maxLength] + "...";
}
