using System.Security.Claims;
using AiInterviewCoach.Application.Features.Interviews;
using AiInterviewCoach.Application.Features.Interviews.Agent;
using AiInterviewCoach.Application.Features.Reports;
using AiInterviewCoach.Domain.Questions;
using Microsoft.AspNetCore.Mvc;

namespace AiInterviewCoach.Web.Features.Interviews;

public static class InterviewEndpoints
{
    public static void MapInterviewEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/interviews")
            .WithTags("Interviews")
            .RequireAuthorization();

        // Creates and starts an interview; returns the first question.
        group.MapPost("/", async (
            [FromBody] StartInterviewBody body, ClaimsPrincipal user,
            [FromServices] InterviewCoachAgent agent, CancellationToken ct) =>
        {
            if (!TryCandidateId(user, out var candidateId)) return Results.Unauthorized();
            if (!Enum.TryParse<InterviewMode>(body.Mode, true, out var mode) || !Enum.IsDefined(mode))
                return Results.BadRequest(new { error = "Unknown interview mode." });

            return await GuardedAsync(async () =>
            {
                var state = await agent.StartInterviewAsync(candidateId,
                    new StartInterviewRequest(mode, body.JobDescriptionId, body.Technology, body.QuestionCount), ct);
                return Results.Ok(state);
            });
        });

        group.MapGet("/", async (ClaimsPrincipal user, [FromServices] InterviewCoachAgent agent, CancellationToken ct) =>
            !TryCandidateId(user, out var candidateId) ? Results.Unauthorized() : Results.Ok(await agent.ListAsync(candidateId, ct)));

        group.MapGet("/{id:guid}", async (Guid id, ClaimsPrincipal user, [FromServices] InterviewCoachAgent agent, CancellationToken ct) =>
        {
            if (!TryCandidateId(user, out var candidateId)) return Results.Unauthorized();
            var state = await agent.GetStateAsync(candidateId, id, ct);
            return state is null ? Results.NotFound(new { error = "Interview not found." }) : Results.Ok(state);
        });

        group.MapGet("/{id:guid}/next-question", async (Guid id, ClaimsPrincipal user, [FromServices] InterviewCoachAgent agent, CancellationToken ct) =>
        {
            if (!TryCandidateId(user, out var candidateId)) return Results.Unauthorized();
            var state = await agent.GetStateAsync(candidateId, id, ct);
            return state is null ? Results.NotFound(new { error = "Interview not found." }) : Results.Ok(state);
        });

        group.MapPost("/{id:guid}/answers", async (
            Guid id, [FromBody] SubmitAnswerBody body, ClaimsPrincipal user,
            [FromServices] InterviewCoachAgent agent, CancellationToken ct) =>
        {
            if (!TryCandidateId(user, out var candidateId)) return Results.Unauthorized();
            return await GuardedAsync(async () =>
            {
                var result = await agent.SubmitAnswerAsync(candidateId, id, body.Answer ?? string.Empty, ct, body.Language);
                return result is null ? Results.NotFound(new { error = "Interview not found." }) : Results.Ok(result);
            });
        });

        // Programming round: submit code for the current programming question. Code is evaluated by AI / static
        // analysis only and is NEVER executed on the server.
        group.MapPost("/{id:guid}/programming-submissions", async (
            Guid id, [FromBody] ProgrammingSubmissionBody body, ClaimsPrincipal user,
            [FromServices] InterviewCoachAgent agent, CancellationToken ct) =>
        {
            if (!TryCandidateId(user, out var candidateId)) return Results.Unauthorized();
            return await GuardedAsync(async () =>
            {
                var result = await agent.SubmitAnswerAsync(candidateId, id, body.Code ?? string.Empty, ct, body.Language, requireCode: true);
                return result is null ? Results.NotFound(new { error = "Interview not found." }) : Results.Ok(result);
            });
        });

        // Interview report (generated when the interview completes; generated on demand otherwise).
        group.MapGet("/{id:guid}/report", async (Guid id, ClaimsPrincipal user, [FromServices] ReportService reports, CancellationToken ct) =>
        {
            if (!TryCandidateId(user, out var candidateId)) return Results.Unauthorized();
            return await GuardedAsync(async () =>
            {
                var report = await reports.GetOrGenerateAsync(candidateId, id, ct);
                return report is null ? Results.NotFound(new { error = "Interview not found." }) : Results.Ok(report);
            });
        });

        app.MapGet("/api/reports", async (ClaimsPrincipal user, [FromServices] ReportService reports, CancellationToken ct) =>
            !TryCandidateId(user, out var candidateId) ? Results.Unauthorized() : Results.Ok(await reports.ListAsync(candidateId, 20, ct)))
            .WithTags("Interviews").RequireAuthorization();
    }

    private static bool TryCandidateId(ClaimsPrincipal user, out Guid id) =>
        Guid.TryParse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value, out id);

    private static async Task<IResult> GuardedAsync(Func<Task<IResult>> action)
    {
        try { return await action(); }
        catch (ArgumentException ex) { return Results.BadRequest(new { error = ex.Message }); }
        catch (KeyNotFoundException ex) { return Results.NotFound(new { error = ex.Message }); }
        catch (InvalidOperationException ex) { return Results.Conflict(new { error = ex.Message }); }
        catch (AgentGuardrailException) { return Results.Problem("The interview agent exceeded its safety limits.", statusCode: 500); }
    }
}

public record StartInterviewBody(string Mode, Guid? JobDescriptionId, string? Technology, int? QuestionCount);
public record SubmitAnswerBody(string? Answer, string? Language = null);
public record ProgrammingSubmissionBody(string? Code, string? Language);
