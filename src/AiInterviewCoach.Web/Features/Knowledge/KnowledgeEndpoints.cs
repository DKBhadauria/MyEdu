using System.Security.Claims;
using AiInterviewCoach.Application.Features.Knowledge;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;

namespace AiInterviewCoach.Web.Features.Knowledge;

/// <summary>Knowledge base (RAG) endpoints. Candidates see built-in documents plus their own; nothing else.</summary>
public static class KnowledgeEndpoints
{
    private const long MaxRequestBytes = 6 * 1024 * 1024;

    public static void MapKnowledgeEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/knowledge")
            .WithTags("Knowledge")
            .RequireAuthorization();

        group.MapPost("/documents", async (
            IFormFile? file, [FromForm] string? technology, [FromForm] string? sourceUrl,
            ClaimsPrincipal user, [FromServices] KnowledgeService service, CancellationToken ct) =>
        {
            if (!TryCandidateId(user, out var candidateId)) return Results.Unauthorized();
            if (file is null || file.Length == 0) return Results.BadRequest(new { error = "No file was provided." });

            return await GuardedAsync(async () =>
            {
                await using var stream = file.OpenReadStream();
                var result = await service.UploadAsync(candidateId, Path.GetFileName(file.FileName), file.ContentType, file.Length, stream, technology, sourceUrl, ct);
                return result.AlreadyIndexed ? Results.Ok(result) : Results.Created($"/api/knowledge/documents/{result.Document.Id}", result);
            });
        }).DisableAntiforgery().WithMetadata(new RequestSizeLimitAttribute(MaxRequestBytes));

        group.MapGet("/documents", async (ClaimsPrincipal user, [FromServices] KnowledgeService service, CancellationToken ct) =>
            !TryCandidateId(user, out var candidateId) ? Results.Unauthorized() : Results.Ok(await service.ListAsync(candidateId, ct)));

        group.MapDelete("/documents/{id:guid}", async (Guid id, ClaimsPrincipal user, [FromServices] KnowledgeService service, CancellationToken ct) =>
        {
            if (!TryCandidateId(user, out var candidateId)) return Results.Unauthorized();
            return await service.DeleteAsync(candidateId, id, ct) ? Results.NoContent() : Results.NotFound(new { error = "Document not found." });
        });

        group.MapPost("/search", async ([FromBody] SearchBody body, ClaimsPrincipal user, [FromServices] RagService rag, CancellationToken ct) =>
        {
            if (!TryCandidateId(user, out var candidateId)) return Results.Unauthorized();
            return await GuardedAsync(async () => Results.Ok(await rag.SearchAsync(candidateId, body.Query ?? string.Empty, body.Technology, body.TopK, ct)));
        });

        group.MapPost("/ask", async ([FromBody] AskBody body, ClaimsPrincipal user, [FromServices] RagService rag, CancellationToken ct) =>
        {
            if (!TryCandidateId(user, out var candidateId)) return Results.Unauthorized();
            return await GuardedAsync(async () => Results.Ok(await rag.AskAsync(candidateId, body.Question ?? string.Empty, body.Technology, ct)));
        });
    }

    private static bool TryCandidateId(ClaimsPrincipal user, out Guid id) =>
        Guid.TryParse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value, out id);

    private static async Task<IResult> GuardedAsync(Func<Task<IResult>> action)
    {
        try { return await action(); }
        catch (KnowledgeValidationException ex) { return Results.BadRequest(new { error = ex.Message }); }
        catch (HttpRequestException) { return Results.Problem("The knowledge service is temporarily unavailable. Please try again.", statusCode: 503); }
    }
}

public record SearchBody(string? Query, string? Technology, int? TopK);
public record AskBody(string? Question, string? Technology);
