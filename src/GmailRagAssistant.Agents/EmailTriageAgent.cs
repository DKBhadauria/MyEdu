using System.Text.Json;
using Microsoft.Extensions.Logging;
using GmailRagAssistant.Core.Data;
using GmailRagAssistant.Core.Llm;
using GmailRagAssistant.Core.Prompts;

namespace GmailRagAssistant.Agents;

public interface IEmailTriageAgent
{
    /// <summary>Classifies every cached email as needing a reply or not, using Prompts/email_classification.md.</summary>
    Task ClassifyAllAsync(CancellationToken cancellationToken = default);
}

public sealed class EmailTriageAgent : IEmailTriageAgent
{
    private const string PromptName = "email_classification";

    private readonly IEmailRepository _emailRepository;
    private readonly ILlmRouter _llmRouter;
    private readonly IPromptTemplateLoader _promptLoader;
    private readonly ILogger<EmailTriageAgent> _logger;

    public EmailTriageAgent(
        IEmailRepository emailRepository,
        ILlmRouter llmRouter,
        IPromptTemplateLoader promptLoader,
        ILogger<EmailTriageAgent> logger)
    {
        _emailRepository = emailRepository;
        _llmRouter = llmRouter;
        _promptLoader = promptLoader;
        _logger = logger;
    }

    public async Task ClassifyAllAsync(CancellationToken cancellationToken = default)
    {
        var emails = await _emailRepository.GetAllAsync(cancellationToken);

        foreach (var email in emails)
        {
            var variables = new Dictionary<string, string>
            {
                ["sender"] = email.Sender,
                ["subject"] = email.Subject,
                ["date"] = email.ReceivedAt.ToString("u"),
                ["emailBody"] = email.Body
            };

            var prompt = await _promptLoader.RenderAsync(PromptName, variables, cancellationToken);

            try
            {
                var raw = await _llmRouter.CompleteAsync(prompt, cancellationToken);
                var classification = ParseClassification(raw);

                await _emailRepository.UpdateClassificationAsync(
                    email.MessageId, classification.NeedsReply, classification.Reason, classification.Priority, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to classify email {MessageId}; leaving it unclassified.", email.MessageId);
            }
        }
    }

    private static Classification ParseClassification(string raw)
    {
        var jsonStart = raw.IndexOf('{');
        var jsonEnd = raw.LastIndexOf('}');
        if (jsonStart < 0 || jsonEnd <= jsonStart)
        {
            throw new InvalidOperationException($"Classification response was not JSON: {raw}");
        }

        var json = raw[jsonStart..(jsonEnd + 1)];
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        return new Classification(
            root.GetProperty("needsReply").GetBoolean(),
            root.TryGetProperty("reason", out var reason) ? reason.GetString() ?? string.Empty : string.Empty,
            root.TryGetProperty("priority", out var priority) ? priority.GetString() ?? "normal" : "normal");
    }

    private readonly record struct Classification(bool NeedsReply, string Reason, string Priority);
}
