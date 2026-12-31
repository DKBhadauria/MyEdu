namespace GmailRagAssistant.Core.Llm;

public interface ILlmClient
{
    string ProviderName { get; }

    Task<string> CompleteAsync(string promptText, CancellationToken cancellationToken = default);
}

public interface IEmbeddingClient
{
    Task<float[]> EmbedAsync(string text, CancellationToken cancellationToken = default);
}

public interface ILlmRouter
{
    Task<string> CompleteAsync(string promptText, CancellationToken cancellationToken = default);

    Task<float[]> EmbedAsync(string text, CancellationToken cancellationToken = default);
}
