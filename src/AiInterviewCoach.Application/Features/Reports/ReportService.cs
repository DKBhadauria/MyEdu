using System.Text.Json;
using AiInterviewCoach.Application.Common.Interfaces;
using AiInterviewCoach.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AiInterviewCoach.Application.Features.Reports;

/// <summary>Generates, persists and serves interview reports. Always scoped to the owning candidate.</summary>
public sealed class ReportService
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = false };

    private readonly IAppDbContext _db;
    private readonly ICandidateMemoryStore _memory;
    private readonly ILogger<ReportService> _logger;

    public ReportService(IAppDbContext db, ICandidateMemoryStore memory, ILogger<ReportService> logger)
    {
        _db = db;
        _memory = memory;
        _logger = logger;
    }

    /// <summary>Returns the stored report, generating and persisting it first if needed (idempotent). Null if the interview is not the candidate's.</summary>
    public async Task<InterviewReport?> GetOrGenerateAsync(Guid candidateId, Guid interviewId, CancellationToken ct = default)
    {
        var existing = await _db.InterviewReports.AsNoTracking()
            .FirstOrDefaultAsync(r => r.InterviewSessionId == interviewId && r.CandidateId == candidateId, ct);
        if (existing is not null) return Deserialize(existing.ReportJson);

        var session = await _db.InterviewSessions.Include(s => s.Questions)
            .FirstOrDefaultAsync(s => s.Id == interviewId && s.CandidateId == candidateId, ct);
        if (session is null) return null;                 // not found / not yours
        if (session.Status != InterviewStatus.Completed)
            throw new InvalidOperationException("The interview is not completed yet, so there is no report.");

        IReadOnlyList<CandidateEvaluationMemory> lastFive = [];
        try { lastFive = await _memory.GetLastFiveEvaluationsAsync(candidateId, ct); }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning("Memory unavailable ({Error}); report will compare against this interview only.", ex.GetType().Name);
        }

        var report = InterviewReportBuilder.Build(session, lastFive, DateTime.UtcNow);
        try
        {
            _db.InterviewReports.Add(new InterviewReportRecord(candidateId, interviewId, report.OverallScore, report.Readiness.Score, JsonSerializer.Serialize(report, Json)));
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Lost a race with a concurrent generation (unique index on the interview): return the winner.
            var winner = await _db.InterviewReports.AsNoTracking().FirstOrDefaultAsync(r => r.InterviewSessionId == interviewId && r.CandidateId == candidateId, ct);
            if (winner is not null) return Deserialize(winner.ReportJson);
            throw;
        }
        return report;
    }

    public async Task<IReadOnlyList<ReportSummaryDto>> ListAsync(Guid candidateId, int take = 20, CancellationToken ct = default)
    {
        var rows = await _db.InterviewReports.AsNoTracking().Where(r => r.CandidateId == candidateId).ToListAsync(ct);
        return rows.OrderByDescending(r => r.GeneratedAt).Take(Math.Clamp(take, 1, 50))
            .Select(r => new ReportSummaryDto(r.InterviewSessionId, r.GeneratedAt, r.OverallScore, r.ReadinessScore)).ToList();
    }

    private static InterviewReport Deserialize(string json) =>
        JsonSerializer.Deserialize<InterviewReport>(json, Json) ?? throw new InvalidOperationException("Stored report is corrupt.");
}
