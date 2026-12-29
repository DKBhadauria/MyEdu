using System.Security.Claims;
using AiInterviewCoach.Application.Features.Candidates.Commands.CreateJobDescription;
using AiInterviewCoach.Application.Features.Candidates.Commands.UpdateCandidateProfile;
using AiInterviewCoach.Application.Features.Candidates.Commands.UploadAndAnalyzeResume;
using AiInterviewCoach.Application.Features.Candidates.DTOs;
using AiInterviewCoach.Application.Features.Candidates.Queries.GetCandidateProfile;
using AiInterviewCoach.Application.Features.Candidates.Queries.GetCandidateResume;
using AiInterviewCoach.Application.Features.Candidates.Queries.GetJobDescriptions;
using AiInterviewCoach.Application.Features.Candidates.Queries.GetSkillGapAnalysis;
using Microsoft.AspNetCore.Mvc;

namespace AiInterviewCoach.Web.Features.Candidates;

public static class CandidateEndpoints
{
    public static void MapCandidateEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/candidates")
            .WithTags("Candidates")
            .RequireAuthorization();

        group.MapGet("/profile", async (
            ClaimsPrincipal user,
            [FromServices] GetCandidateProfileQueryHandler handler,
            CancellationToken cancellationToken) =>
        {
            var candidateIdStr = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(candidateIdStr) || !Guid.TryParse(candidateIdStr, out var candidateId))
            {
                return Results.Unauthorized();
            }

            var profile = await handler.Handle(new GetCandidateProfileQuery(candidateId), cancellationToken);
            if (profile is null)
            {
                return Results.NotFound(new { message = "Candidate profile not found." });
            }

            return Results.Ok(profile);
        });

        group.MapPut("/profile", async (
            [FromBody] UpdateProfileRequest request,
            ClaimsPrincipal user,
            [FromServices] UpdateCandidateProfileCommandHandler handler,
            CancellationToken cancellationToken) =>
        {
            var candidateIdStr = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(candidateIdStr) || !Guid.TryParse(candidateIdStr, out var candidateId))
            {
                return Results.Unauthorized();
            }

            try
            {
                var command = new UpdateCandidateProfileCommand(
                    candidateId,
                    request.FullName,
                    request.TotalExperienceYears,
                    request.Summary,
                    request.ResumeEmail,
                    request.Skills);

                var updated = await handler.Handle(command, cancellationToken);
                return Results.Ok(updated);
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
            catch (KeyNotFoundException)
            {
                return Results.NotFound(new { message = "Candidate profile not found." });
            }
        });

        group.MapPost("/resume", async (
            IFormFile? file,
            ClaimsPrincipal user,
            [FromServices] UploadAndAnalyzeResumeCommandHandler handler,
            CancellationToken cancellationToken) =>
        {
            var candidateIdStr = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(candidateIdStr) || !Guid.TryParse(candidateIdStr, out var candidateId))
            {
                return Results.Unauthorized();
            }

            if (file is null || file.Length == 0)
            {
                return Results.BadRequest(new { error = "No resume file was provided." });
            }

            try
            {
                using var stream = file.OpenReadStream();
                var command = new UploadAndAnalyzeResumeCommand(
                    candidateId,
                    file.FileName,
                    file.ContentType,
                    file.Length,
                    stream);

                var result = await handler.Handle(command, cancellationToken);
                return Results.Ok(result);
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
            catch (KeyNotFoundException)
            {
                return Results.NotFound(new { message = "Candidate profile not found." });
            }
        }).DisableAntiforgery();

        group.MapGet("/resume", async (
            ClaimsPrincipal user,
            [FromServices] GetCandidateResumeQueryHandler handler,
            CancellationToken cancellationToken) =>
        {
            var candidateIdStr = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(candidateIdStr) || !Guid.TryParse(candidateIdStr, out var candidateId))
            {
                return Results.Unauthorized();
            }

            var resume = await handler.Handle(new GetCandidateResumeQuery(candidateId), cancellationToken);
            if (resume is null)
            {
                return Results.NotFound(new { message = "No resume found for this candidate." });
            }

            return Results.Ok(resume);
        });

        // ─── Phase 6: Job Description & Skill Gap Endpoints ──────────────────
        group.MapPost("/job-descriptions", async (
            [FromBody] SubmitJobDescriptionRequest request,
            ClaimsPrincipal user,
            [FromServices] CreateJobDescriptionCommandHandler handler,
            CancellationToken cancellationToken) =>
        {
            var candidateIdStr = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(candidateIdStr) || !Guid.TryParse(candidateIdStr, out var candidateId))
            {
                return Results.Unauthorized();
            }

            if (string.IsNullOrWhiteSpace(request.Title) || string.IsNullOrWhiteSpace(request.RawText))
            {
                return Results.BadRequest(new { error = "Title and RawText are required." });
            }

            try
            {
                var command = new CreateJobDescriptionCommand(candidateId, request.Title, request.Company, request.RawText);
                var created = await handler.HandleAsync(command, cancellationToken);
                return Results.Ok(created);
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
            catch (InvalidOperationException ex)
            {
                return Results.NotFound(new { error = ex.Message });
            }
        }).DisableAntiforgery();

        group.MapGet("/job-descriptions", async (
            ClaimsPrincipal user,
            [FromServices] GetJobDescriptionsQueryHandler handler,
            CancellationToken cancellationToken) =>
        {
            var candidateIdStr = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(candidateIdStr) || !Guid.TryParse(candidateIdStr, out var candidateId))
            {
                return Results.Unauthorized();
            }

            var list = await handler.HandleAsync(new GetJobDescriptionsQuery(candidateId), cancellationToken);
            return Results.Ok(list);
        });

        group.MapGet("/job-descriptions/{id:guid}/skill-gap", async (
            Guid id,
            ClaimsPrincipal user,
            [FromServices] GetSkillGapAnalysisQueryHandler handler,
            CancellationToken cancellationToken) =>
        {
            var candidateIdStr = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(candidateIdStr) || !Guid.TryParse(candidateIdStr, out var candidateId))
            {
                return Results.Unauthorized();
            }

            try
            {
                var analysis = await handler.HandleAsync(new GetSkillGapAnalysisQuery(candidateId, id), cancellationToken);
                return Results.Ok(analysis);
            }
            catch (InvalidOperationException ex)
            {
                return Results.NotFound(new { error = ex.Message });
            }
        });
    }
}

public record UpdateProfileRequest(
    string? FullName,
    int? TotalExperienceYears,
    string? Summary,
    string? ResumeEmail,
    List<SkillInputDto>? Skills);
