namespace AiInterviewCoach.Application.Common.Interfaces;

/// <summary>Turns text into dense vectors. Implementations: local hashing (dev/tests), Ollama, cloud providers.</summary>
public interface IEmbeddingService
{
    string Name { get; }
    Task<IReadOnlyList<float[]>> EmbedAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken = default);
}
