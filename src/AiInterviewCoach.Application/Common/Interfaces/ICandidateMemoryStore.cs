using AiInterviewCoach.Domain.Entities;

namespace AiInterviewCoach.Application.Common.Interfaces;

/// <summary>One technology's performance within a single completed interview (score 0-100).</summary>
public sealed record TopicObservation(string Technology, string Category, double Score, int Attempts, DateTime At);

public sealed record RecommendationItem(string Text, string? Technology, int Priority);

public sealed record MemoryUpdate(
    CandidateEvaluationMemory Evaluation,
    IReadOnlyList<TopicObservation> Topics,
    IReadOnlyList<CandidateQuestionMemory> Questions);

/// <summary>
/// Abstraction for candidate rolling-memory persistence (SQLite implementation hidden behind this contract).
/// Application logic depends only on this interface. All methods are scoped to a single CandidateId.
/// </summary>
public interface ICandidateMemoryStore
{
    /// <summary>
    /// Atomically saves the evaluation, applies the rolling last-five window, updates topic memory and
    /// recent question history. Returns false (no changes) if this interview was already recorded.
    /// </summary>
    Task<bool> SaveCompletedEvaluationAsync(MemoryUpdate update, CancellationToken cancellationToken = default);

    /// <summary>Newest first, at most five.</summary>
    Task<IReadOnlyList<CandidateEvaluationMemory>> GetLastFiveEvaluationsAsync(Guid candidateId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CandidateTopicMemory>> GetTopicsAsync(Guid candidateId, CancellationToken cancellationToken = default);

    /// <summary>Most recently asked question ids (newest first).</summary>
    Task<IReadOnlyList<string>> GetRecentQuestionIdsAsync(Guid candidateId, int take, CancellationToken cancellationToken = default);

    Task ReplaceRecommendationsAsync(Guid candidateId, IReadOnlyList<RecommendationItem> items, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CandidateRecommendationMemory>> GetRecommendationsAsync(Guid candidateId, CancellationToken cancellationToken = default);
}
