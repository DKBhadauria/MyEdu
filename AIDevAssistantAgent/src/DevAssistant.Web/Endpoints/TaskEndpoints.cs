using DevAssistant.Application.Abstractions;
using DevAssistant.Application.Models;

namespace DevAssistant.Web.Endpoints;

public static class TaskEndpoints
{
    public static IEndpointRouteBuilder MapTaskEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/tasks")
            .WithTags("Tasks");

        group.MapPost("/", async (
            CreateTaskRequest request,
            ITaskCoordinator coordinator,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var result = await coordinator.CreateAsync(
                    request,
                    cancellationToken);

                return Results.Created(
                    $"/api/tasks/{result.Id}",
                    result);
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        });

        group.MapGet("/", async (
            ITaskCoordinator coordinator,
            CancellationToken cancellationToken) =>
        {
            var tasks = await coordinator.GetAllAsync(cancellationToken);
            return Results.Ok(tasks);
        });

        group.MapGet("/{id:int}", async (
            int id,
            ITaskCoordinator coordinator,
            CancellationToken cancellationToken) =>
        {
            var task = await coordinator.GetByIdAsync(id, cancellationToken);

            return task is null
                ? Results.NotFound(new { error = $"Task {id} was not found." })
                : Results.Ok(task);
        });

        group.MapPost("/{id:int}/cancel", async (
            int id,
            ITaskCoordinator coordinator,
            CancellationToken cancellationToken) =>
        {
            var task = await coordinator.CancelAsync(id, cancellationToken);

            return task is null
                ? Results.NotFound(new { error = $"Task {id} was not found." })
                : Results.Ok(task);
        });

        return endpoints;
    }
}