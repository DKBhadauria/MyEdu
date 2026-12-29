using AiInterviewCoach.Application.Common.Interfaces;
using AiInterviewCoach.Application.Features.Memory;
using AiInterviewCoach.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace AiInterviewCoach.Infrastructure.Persistence;

/// <summary>SQLite implementation of <see cref="ICandidateMemoryStore"/>. All queries are scoped by CandidateId.</summary>
public sealed class SqliteCandidateMemoryStore : ICandidateMemoryStore
{
    public const int MaxQuestionHistory = 200;

    private readonly CandidateMemoryDbContext _db;

    public SqliteCandidateMemoryStore(CandidateMemoryDbContext db) => _db = db;

    public async Task<bool> SaveCompletedEvaluationAsync(MemoryUpdate update, CancellationToken ct = default)
    {
        var ev = update.Evaluation;
        var candidateId = ev.CandidateId;

        if (await _db.EvaluationMemories.AnyAsync(e => e.CandidateId == candidateId && e.InterviewId == ev.InterviewId, ct))
            return false; // idempotent: this interview is already in memory

        // 1-5: save, load, order, keep latest five, remove older
        var existing = await _db.EvaluationMemories.Where(e => e.CandidateId == candidateId).ToListAsync(ct);
        var (keep, remove) = RollingEvaluationWindow.Apply(existing.Append(ev));
        _db.EvaluationMemories.RemoveRange(remove.Where(r => !ReferenceEquals(r, ev)));
        if (keep.Contains(ev)) _db.EvaluationMemories.Add(ev);

        // 6-7: topic memory (trend / weak / strong flags are recomputed by Observe)
        var topics = await _db.TopicMemories.Where(t => t.CandidateId == candidateId).ToListAsync(ct);
        foreach (var obs in update.Topics)
        {
            var topic = topics.FirstOrDefault(t => t.Technology == obs.Technology);
            if (topic is null)
            {
                topic = new CandidateTopicMemory(candidateId, obs.Technology);
                _db.TopicMemories.Add(topic);
                topics.Add(topic);
            }
            topic.Observe(obs.Score, obs.Category, obs.Attempts, obs.At);
        }

        // recent question history (bounded to the newest MaxQuestionHistory)
        var history = await _db.QuestionMemories.Where(q => q.CandidateId == candidateId).ToListAsync(ct);
        var keepQuestions = history.Concat(update.Questions)
            .OrderByDescending(q => q.AskedAt).Take(MaxQuestionHistory).ToHashSet();
        _db.QuestionMemories.RemoveRange(history.Where(q => !keepQuestions.Contains(q)));
        _db.QuestionMemories.AddRange(update.Questions.Where(keepQuestions.Contains));


        // 8: persist (single SaveChanges = single transaction)
        await _db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<IReadOnlyList<CandidateEvaluationMemory>> GetLastFiveEvaluationsAsync(Guid candidateId, CancellationToken ct = default)
    {
        var all = await _db.EvaluationMemories.AsNoTracking().Where(e => e.CandidateId == candidateId).ToListAsync(ct);
        return RollingEvaluationWindow.Apply(all).Keep;
    }

    public async Task<IReadOnlyList<CandidateTopicMemory>> GetTopicsAsync(Guid candidateId, CancellationToken ct = default) =>
        await _db.TopicMemories.AsNoTracking().Where(t => t.CandidateId == candidateId).OrderBy(t => t.Technology).ToListAsync(ct);

    public async Task<IReadOnlyList<string>> GetRecentQuestionIdsAsync(Guid candidateId, int take, CancellationToken ct = default)
    {
        var rows = await _db.QuestionMemories.AsNoTracking().Where(q => q.CandidateId == candidateId).ToListAsync(ct);
        return rows.OrderByDescending(q => q.AskedAt).Take(take).Select(q => q.QuestionId).ToList();
    }

    public async Task ReplaceRecommendationsAsync(Guid candidateId, IReadOnlyList<RecommendationItem> items, CancellationToken ct = default)
    {
        _db.RecommendationMemories.RemoveRange(await _db.RecommendationMemories.Where(r => r.CandidateId == candidateId).ToListAsync(ct));
        _db.RecommendationMemories.AddRange(items.Select(i => new CandidateRecommendationMemory(candidateId, i.Text, i.Technology, i.Priority)));
        await _db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<CandidateRecommendationMemory>> GetRecommendationsAsync(Guid candidateId, CancellationToken ct = default) =>
        await _db.RecommendationMemories.AsNoTracking().Where(r => r.CandidateId == candidateId).OrderBy(r => r.Priority).ToListAsync(ct);
}
