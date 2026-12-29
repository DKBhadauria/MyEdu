
using DevAssistant.Domain.Entities;
using DevAssistant.Domain.Enums;
using DevAssistant.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace DevAssistant.UnitTests.Persistence;

public class DevAssistantDbContextTests
{
    private static DbContextOptions<DevAssistantDbContext>
        CreateOptions(SqliteConnection connection)
    {
        return new DbContextOptionsBuilder<DevAssistantDbContext>()
            .UseSqlite(connection)
            .Options;
    }

    [Fact]
    public async Task SaveTaskWithRunAndSteps_ShouldPersistRelationships()
    {
        await using var connection =
            new SqliteConnection("Data Source=:memory:");

        await connection.OpenAsync();

        var options = CreateOptions(connection);

        await using var context = new DevAssistantDbContext(options);

        await context.Database.EnsureCreatedAsync();

        var repository = new Repository
        {
            Name = "Sample Repository",
            LocalPath = @"C:\Projects\Sample",
            IsTrusted = false,
            CreatedAtUtc = DateTime.UtcNow,
            UpdatedAtUtc = DateTime.UtcNow
        };

        var task = new DeveloperTask
        {
            Repository = repository,
            TaskType = TaskType.CodeReview,
            Title = "Review sample code",
            Status = DevAssistant.Domain.Enums.TaskStatus.Pending,
            CreatedAtUtc = DateTime.UtcNow
        };

        var run = new AgentRun
        {
            DeveloperTask = task,
            ModelName = "qwen2.5-coder:7b",
            Status = AgentRunStatus.Pending,
            StartedAtUtc = DateTime.UtcNow
        };

        run.Steps.Add(new AgentRunStep
        {
            StepType = AgentRunStepType.Initialize,
            Name = "Initialize task",
            Status = AgentRunStepStatus.Pending,
            SequenceNumber = 1
        });

        run.Steps.Add(new AgentRunStep
        {
            StepType = AgentRunStepType.PrepareContext,
            Name = "Prepare context",
            Status = AgentRunStepStatus.Pending,
            SequenceNumber = 2
        });

        task.Runs.Add(run);

        context.DeveloperTasks.Add(task);

        await context.SaveChangesAsync();

        var savedTask = await context.DeveloperTasks
            .Include(x => x.Repository)
            .Include(x => x.Runs)
                .ThenInclude(x => x.Steps)
            .FirstAsync();

        Assert.NotNull(savedTask.Repository);
        Assert.Equal("Sample Repository", savedTask.Repository.Name);

        Assert.Single(savedTask.Runs);
        Assert.Equal(2, savedTask.Runs.First().Steps.Count);
    }

    [Fact]
    public async Task DeleteRepository_ShouldPreserveTaskAndSetRepositoryIdToNull()
    {
        await using var connection =
            new SqliteConnection("Data Source=:memory:");

        await connection.OpenAsync();

        var options = CreateOptions(connection);

        await using var context = new DevAssistantDbContext(options);

        await context.Database.EnsureCreatedAsync();

        var repository = new Repository
        {
            Name = "Test Repository",
            LocalPath = @"C:\Projects\Test",
            CreatedAtUtc = DateTime.UtcNow,
            UpdatedAtUtc = DateTime.UtcNow
        };

        var task = new DeveloperTask
        {
            Repository = repository,
            TaskType = TaskType.General,
            Title = "General task",
            Status = DevAssistant.Domain.Enums.TaskStatus.Pending,
            CreatedAtUtc = DateTime.UtcNow
        };

        context.DeveloperTasks.Add(task);

        await context.SaveChangesAsync();

        context.Repositories.Remove(repository);

        await context.SaveChangesAsync();

        var savedTask = await context.DeveloperTasks
            .FirstAsync();

        Assert.Null(savedTask.RepositoryId);
        Assert.Equal("General task", savedTask.Title);
    }

    [Fact]
    public async Task DeleteTask_ShouldCascadeDeleteRunsAndSteps()
    {
        await using var connection =
            new SqliteConnection("Data Source=:memory:");

        await connection.OpenAsync();

        var options = CreateOptions(connection);

        await using var context = new DevAssistantDbContext(options);

        await context.Database.EnsureCreatedAsync();

        var task = new DeveloperTask
        {
            TaskType = TaskType.CodeReview,
            Title = "Task to delete",
            Status = DevAssistant.Domain.Enums.TaskStatus.Pending,
            CreatedAtUtc = DateTime.UtcNow
        };

        var run = new AgentRun
        {
            DeveloperTask = task,
            ModelName = "qwen2.5-coder:7b",
            Status = AgentRunStatus.Pending,
            StartedAtUtc = DateTime.UtcNow
        };

        run.Steps.Add(new AgentRunStep
        {
            StepType = AgentRunStepType.Initialize,
            Name = "Initialize",
            Status = AgentRunStepStatus.Pending,
            SequenceNumber = 1
        });

        task.Runs.Add(run);

        context.DeveloperTasks.Add(task);

        await context.SaveChangesAsync();

        context.DeveloperTasks.Remove(task);

        await context.SaveChangesAsync();

        Assert.Equal(0, await context.DeveloperTasks.CountAsync());
        Assert.Equal(0, await context.AgentRuns.CountAsync());
        Assert.Equal(0, await context.AgentRunSteps.CountAsync());
    }

    [Fact]
    public async Task DuplicateStepSequenceNumber_ShouldBeRejected()
    {
        await using var connection =
            new SqliteConnection("Data Source=:memory:");

        await connection.OpenAsync();

        var options = CreateOptions(connection);

        await using var context = new DevAssistantDbContext(options);

        await context.Database.EnsureCreatedAsync();

        var task = new DeveloperTask
        {
            TaskType = TaskType.General,
            Title = "Test task",
            Status = DevAssistant.Domain.Enums.TaskStatus.Pending,
            CreatedAtUtc = DateTime.UtcNow
        };

        var run = new AgentRun
        {
            DeveloperTask = task,
            ModelName = "qwen2.5-coder:7b",
            Status = AgentRunStatus.Pending,
            StartedAtUtc = DateTime.UtcNow
        };

        run.Steps.Add(new AgentRunStep
        {
            StepType = AgentRunStepType.Initialize,
            Name = "First step",
            Status = AgentRunStepStatus.Pending,
            SequenceNumber = 1
        });

        context.AgentRuns.Add(run);

        await context.SaveChangesAsync();

        context.AgentRunSteps.Add(new AgentRunStep
        {
            AgentRunId = run.Id,
            StepType = AgentRunStepType.Finalize,
            Name = "Duplicate sequence",
            Status = AgentRunStepStatus.Pending,
            SequenceNumber = 1
        });

        await Assert.ThrowsAsync<DbUpdateException>(
            () => context.SaveChangesAsync());
    }
}
