using System.Security.Claims;
using AiInterviewCoach.Application.Features.Memory;
using Microsoft.AspNetCore.Mvc;

namespace AiInterviewCoach.Web.Features.Memory;

/// <summary>Read endpoints over the candidate's rolling memory. A candidate can only read their own data.</summary>
public static class MemoryEndpoints
{
    public static void MapMemoryEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/candidates/{id:guid}")
            .WithTags("Candidate Memory")
            .RequireAuthorization();

        group.MapGet("/progress", (Guid id, ClaimsPrincipal user, [FromServices] CandidateMemoryService svc, CancellationToken ct) =>
            Guarded(id, user, async () =>
            {
                var s = await svc.GetSnapshotAsync(id, ct);
                return Results.Ok(new ProgressResponse(
                    s.LastFiveEvaluations.Count, s.WeakAreas, s.StrongAreas,
                    s.Topics.Select(t => new TopicResponse(t.Technology, t.Category, t.Score, t.Trend, t.AttemptCount, t.LastAttemptedAt, t.IsWeakArea, t.IsStrongArea)).ToList()));
            }));

        group.MapGet("/evaluations/last-five", (Guid id, ClaimsPrincipal user, [FromServices] CandidateMemoryService svc, CancellationToken ct) =>
            Guarded(id, user, async () =>
            {
                var s = await svc.GetSnapshotAsync(id, ct);
                return Results.Ok(s.LastFiveEvaluations.Select(e => new EvaluationResponse(
                    e.InterviewId, e.EvaluationDate, e.OverallScore, e.TechnicalScore, e.CodingScore, e.ArchitectureScore,
                    e.SystemDesignScore, e.CloudScore, e.AiScore, e.CommunicationScore, e.ConfidenceScore,
                    e.QuestionsAttempted, e.QuestionsAnsweredCorrectly, e.WeakTopicCount, e.StrongTopicCount, e.DurationSeconds)).ToList());
            }));

        group.MapGet("/performance-trend", (Guid id, ClaimsPrincipal user, [FromServices] CandidateMemoryService svc, CancellationToken ct) =>
            Guarded(id, user, async () => Results.Ok((await svc.GetSnapshotAsync(id, ct)).Trend)));

        group.MapGet("/recommendations", (Guid id, ClaimsPrincipal user, [FromServices] CandidateMemoryService svc, CancellationToken ct) =>
            Guarded(id, user, async () =>
                Results.Ok((await svc.GetSnapshotAsync(id, ct)).Recommendations.Select(r => new RecommendationResponse(r.Text, r.Technology, r.Priority)).ToList())));
    }

    private static async Task<IResult> Guarded(Guid id, ClaimsPrincipal user, Func<Task<IResult>> action)
    {
        if (!Guid.TryParse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var me)) return Results.Unauthorized();
        // Another candidate's id is indistinguishable from an unknown one.
        if (me != id) return Results.NotFound(new { error = "Candidate not found." });
        return await action();
    }
}

public record TopicResponse(string Technology, string Category, double Score, string Trend, int AttemptCount, DateTime LastAttemptedAt, bool IsWeakArea, bool IsStrongArea);
public record ProgressResponse(int EvaluationsInWindow, IReadOnlyList<string> WeakAreas, IReadOnlyList<string> StrongAreas, IReadOnlyList<TopicResponse> Topics);
public record EvaluationResponse(Guid InterviewId, DateTime EvaluationDate, double OverallScore, double? TechnicalScore, double? CodingScore,
    double? ArchitectureScore, double? SystemDesignScore, double? CloudScore, double? AiScore, double? CommunicationScore, double? ConfidenceScore,
    int QuestionsAttempted, int QuestionsAnsweredCorrectly, int WeakTopicCount, int StrongTopicCount, int? DurationSeconds);
public record RecommendationResponse(string Text, string? Technology, int Priority);
