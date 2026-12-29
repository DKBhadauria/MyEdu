using DevAssistant.Application.Abstractions;
using DevAssistant.Domain.Entities;
using DevAssistant.Domain.Enums;
using DevAssistant.Infrastructure.Options;
using DevAssistant.Infrastructure.Persistence;
using DevAssistant.Infrastructure.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TaskStatus = DevAssistant.Domain.Enums.TaskStatus;

namespace DevAssistant.UnitTests.Services;

public class BackgroundTaskProcessorTests
{
    [Fact]
    public async Task ProcessAsync_TaskDoesNotExist_ShouldSkipProcessing()
    {
        await using var database = await TestDatabase.CreateAsync();

        var processor = CreateProcessor(database.DbContext);

        await processor.ProcessAsync(999);

        var runCount = await database.DbContext.AgentRuns.CountAsync();

        Assert.Equal(0, runCount);
    }

    [Fact]
    public async Task ProcessAsync_TaskIsNotQueued_ShouldSkipProcessing()
    {
        await using var database = await TestDatabase.CreateAsync();

        var task = new DeveloperTask
        {
            TaskType = TaskType.CodeReview,
            Title = "Test code review",
            Status = TaskStatus.Running,
            CreatedAtUtc = DateTime.UtcNow
        };

        database.DbContext.DeveloperTasks.Add(task);
        await database.DbContext.SaveChangesAsync();

        var processor = CreateProcessor(database.DbContext);

        await processor.ProcessAsync(task.Id);

        var savedTask = await database.DbContext.DeveloperTasks
            .AsNoTracking()
            .FirstAsync(x => x.Id == task.Id);

        var runCount = await database.DbContext.AgentRuns.CountAsync();

        Assert.Equal(TaskStatus.Running, savedTask.Status);
        Assert.Equal(0, runCount);
    }

    [Fact]
    public async Task ProcessAsync_QueuedTask_ShouldMarkTaskAndRunAsFailed()
    {
        await using var database = await TestDatabase.CreateAsync();

        var task = new DeveloperTask
        {
            TaskType = TaskType.CodeReview,
            Title = "Review sample repository",
            Description = "Review the code for common issues.",
            Status = TaskStatus.Queued,
            CreatedAtUtc = DateTime.UtcNow
        };

        database.DbContext.DeveloperTasks.Add(task);
        await database.DbContext.SaveChangesAsync();

        var processor = CreateProcessor(database.DbContext);

        await processor.ProcessAsync(task.Id);

        var savedTask = await database.DbContext.DeveloperTasks
            .AsNoTracking()
            .FirstAsync(x => x.Id == task.Id);

        var savedRun = await database.DbContext.AgentRuns
            .AsNoTracking()
            .Include(x => x.Steps)
            .FirstAsync(x => x.DeveloperTaskId == task.Id);

        Assert.Equal(TaskStatus.Failed, savedTask.Status);
        Assert.NotNull(savedTask.StartedAtUtc);
        Assert.NotNull(savedTask.CompletedAtUtc);

        Assert.Equal(AgentRunStatus.Failed, savedRun.Status);
        Assert.Equal("qwen2.5-coder:7b", savedRun.ModelName);
        Assert.NotNull(savedRun.CompletedAtUtc);
        Assert.NotNull(savedRun.DurationMilliseconds);
        Assert.True(savedRun.DurationMilliseconds >= 0);

        Assert.Contains(
            "No execution handler",
            savedRun.ErrorMessage);

        Assert.Equal(2, savedRun.Steps.Count);

        var initializeStep = savedRun.Steps
            .Single(x => x.StepType == AgentRunStepType.Initialize);

        Assert.Equal(
            AgentRunStepStatus.Completed,
            initializeStep.Status);

        var validationStep = savedRun.Steps
            .Single(x => x.StepType == AgentRunStepType.ValidateRequest);

        Assert.Equal(
            AgentRunStepStatus.Failed,
            validationStep.Status);

        Assert.Contains(
            "No execution handler",
            validationStep.ErrorMessage);
    }

    private static BackgroundTaskProcessor CreateProcessor(
        DevAssistantDbContext dbContext)
    {
        var ollamaOptions = Options.Create(new OllamaOptions
        {
            BaseUrl = "http://localhost:11434",
            Model = "qwen2.5-coder:7b",
            TimeoutSeconds = 10
        });

        var executionOptions = Options.Create(new TaskExecutionOptions
        {
            TimeoutSeconds = 600
        });

        // No handlers are registered, so a queued task is expected to
        // fail validation rather than execute.
        var handlers = Array.Empty<ITaskHandler>();

        return new BackgroundTaskProcessor(
            dbContext,
            ollamaOptions,
            executionOptions,
            handlers,
            NullLogger<BackgroundTaskProcessor>.Instance);
    }

    private sealed class TestDatabase : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;

        public DevAssistantDbContext DbContext { get; }

        private TestDatabase(
            SqliteConnection connection,
            DevAssistantDbContext dbContext)
        {
            _connection = connection;
            DbContext = dbContext;
        }

        public static async Task<TestDatabase> CreateAsync()
        {
            var connection = new SqliteConnection(
                "Data Source=:memory:");

            await connection.OpenAsync();

            var options = new DbContextOptionsBuilder<DevAssistantDbContext>()
                .UseSqlite(connection)
                .Options;

            var dbContext = new DevAssistantDbContext(options);

            await dbContext.Database.EnsureCreatedAsync();

            return new TestDatabase(connection, dbContext);
        }

        public async ValueTask DisposeAsync()
        {
            await DbContext.DisposeAsync();
            await _connection.DisposeAsync();
        }
    }
}