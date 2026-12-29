using System.Security.Claims;
using AiInterviewCoach.Application.Features.Questions.Queries;
using AiInterviewCoach.Domain.Questions;
using Microsoft.AspNetCore.Mvc;

namespace AiInterviewCoach.Web.Features.Questions;

public static class QuestionEndpoints
{
    public static void MapQuestionEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/questions")
            .WithTags("Questions")
            .RequireAuthorization();

        // Preview of the resume/JD-driven question set for the authenticated candidate.
        group.MapPost("/preview", async (
            [FromBody] QuestionSetRequest request,
            ClaimsPrincipal user,
            [FromServices] GenerateQuestionSetQueryHandler handler,
            CancellationToken cancellationToken) =>
        {
            var idStr = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!Guid.TryParse(idStr, out var candidateId))
                return Results.Unauthorized();

            if (!Enum.TryParse<InterviewMode>(request.Mode, ignoreCase: true, out var mode) || !Enum.IsDefined(mode))
                return Results.BadRequest(new { error = "Unknown interview mode." });

            try
            {
                var set = await handler.HandleAsync(
                    new GenerateQuestionSetQuery(candidateId, mode, request.JobDescriptionId, request.Technology, request.QuestionCount),
                    cancellationToken);
                return Results.Ok(set);
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
            catch (KeyNotFoundException ex)
            {
                return Results.NotFound(new { error = ex.Message });
            }
        });
    }
}

public record QuestionSetRequest(string Mode, Guid? JobDescriptionId, string? Technology, int? QuestionCount);
