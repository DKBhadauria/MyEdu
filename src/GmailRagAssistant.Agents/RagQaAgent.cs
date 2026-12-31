using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using GmailRagAssistant.Agents.Rag;
using GmailRagAssistant.Core.Configuration;
using GmailRagAssistant.Core.Llm;
using GmailRagAssistant.Core.Prompts;

namespace GmailRagAssistant.Agents;

public interface IRagQaAgent
{
    /// <summary>Answers a question grounded in retrieved document chunks, using Prompts/rag_qa.md.</summary>
    Task<string> AnswerAsync(string question, CancellationToken cancellationToken = default);
}

public sealed class RagQaAgent : IRagQaAgent
{
    private const string PromptName = "rag_qa";

    private readonly IMcpRagClient _mcpClient;
    private readonly ILlmRouter _llmRouter;
    private readonly IPromptTemplateLoader _promptLoader;
    private readonly RagOptions _ragOptions;

    public RagQaAgent(IMcpRagClient mcpClient, ILlmRouter llmRouter, IPromptTemplateLoader promptLoader, IOptions<RagOptions> ragOptions)
    {
        _mcpClient = mcpClient;
        _llmRouter = llmRouter;
        _promptLoader = promptLoader;
        _ragOptions = ragOptions.Value;
    }

    public async Task<string> AnswerAsync(string question, CancellationToken cancellationToken = default)
    {
        var json = await _mcpClient.CallToolAsync(
            "search_documents",
            new Dictionary<string, object?> { ["query"] = question, ["topK"] = _ragOptions.TopK },
            cancellationToken);

        var chunks = JsonSerializer.Deserialize<List<SearchResultChunkDto>>(json) ?? [];

        var contextBuilder = new StringBuilder();
        foreach (var chunk in chunks)
        {
            contextBuilder.Append("[source: ").Append(chunk.SourceName).Append("]\n")
                .Append(chunk.Content).Append("\n\n");
        }

        var variables = new Dictionary<string, string>
        {
            ["contextChunks"] = contextBuilder.Length > 0 ? contextBuilder.ToString() : "(no documents uploaded yet)",
            ["question"] = question
        };

        var prompt = await _promptLoader.RenderAsync(PromptName, variables, cancellationToken);
        return await _llmRouter.CompleteAsync(prompt, cancellationToken);
    }
}
