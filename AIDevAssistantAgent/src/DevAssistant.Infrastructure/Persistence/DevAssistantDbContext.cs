using DevAssistant.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace DevAssistant.Infrastructure.Persistence;

public class DevAssistantDbContext : DbContext
{
    public DevAssistantDbContext(
        DbContextOptions<DevAssistantDbContext> options)
        : base(options)
    {
    }

    public DbSet<AppSetting> AppSettings => Set<AppSetting>();

    public DbSet<Repository> Repositories => Set<Repository>();

    public DbSet<DeveloperTask> DeveloperTasks => Set<DeveloperTask>();

    public DbSet<AgentRun> AgentRuns => Set<AgentRun>();

    public DbSet<AgentRunStep> AgentRunSteps => Set<AgentRunStep>();

    public DbSet<GitPublishOperation> GitPublishOperations
        => Set<GitPublishOperation>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Existing application settings configuration
        modelBuilder.Entity<AppSetting>(entity =>
        {
            entity.ToTable("AppSettings");

            entity.HasKey(x => x.Id);

            entity.Property(x => x.Key)
                .IsRequired()
                .HasMaxLength(100);

            entity.HasIndex(x => x.Key)
                .IsUnique();

            entity.Property(x => x.Value)
                .IsRequired()
                .HasMaxLength(4000);

            entity.Property(x => x.UpdatedAtUtc)
                .IsRequired();
        });

        // Repository configuration
        modelBuilder.Entity<Repository>(entity =>
        {
            entity.ToTable("Repositories");

            entity.HasKey(x => x.Id);

            entity.Property(x => x.Name)
                .IsRequired()
                .HasMaxLength(200);

            entity.Property(x => x.LocalPath)
                .IsRequired()
                .HasMaxLength(1000);

            entity.Property(x => x.RemoteUrl)
                .HasMaxLength(2000);

            entity.Property(x => x.DefaultBranch)
                .HasMaxLength(255);

            entity.Property(x => x.IsTrusted)
                .HasDefaultValue(false);

            entity.HasIndex(x => x.LocalPath);

            entity.HasIndex(x => x.Name);
        });

        // Developer task configuration
        modelBuilder.Entity<DeveloperTask>(entity =>
        {
            entity.ToTable("DeveloperTasks");

            entity.HasKey(x => x.Id);

            entity.Property(x => x.Title)
                .IsRequired()
                .HasMaxLength(200);

            entity.Property(x => x.Description)
                .HasMaxLength(4000);

            entity.Property(x => x.RequestedScope)
                .HasMaxLength(2000);

            entity.Property(x => x.TaskType)
                .IsRequired();

            entity.Property(x => x.Status)
                .IsRequired()
                .HasDefaultValue(
                    DevAssistant.Domain.Enums.TaskStatus.Pending);

            entity.HasIndex(x => x.Status);

            entity.HasIndex(x => x.CreatedAtUtc);

            entity.HasIndex(x => new
            {
                x.RepositoryId,
                x.CreatedAtUtc
            });

            entity.HasOne(x => x.Repository)
                .WithMany(x => x.Tasks)
                .HasForeignKey(x => x.RepositoryId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        // Agent run configuration
        modelBuilder.Entity<AgentRun>(entity =>
        {
            entity.ToTable("AgentRuns");

            entity.HasKey(x => x.Id);

            entity.Property(x => x.ModelName)
                .IsRequired()
                .HasMaxLength(200);

            entity.Property(x => x.PromptVersion)
                .HasMaxLength(100);

            entity.Property(x => x.Status)
                .IsRequired()
                .HasDefaultValue(
                    DevAssistant.Domain.Enums.AgentRunStatus.Pending);

            entity.Property(x => x.ErrorMessage)
                .HasMaxLength(4000);

            entity.HasIndex(x => x.DeveloperTaskId);

            entity.HasIndex(x => x.Status);

            entity.HasOne(x => x.DeveloperTask)
                .WithMany(x => x.Runs)
                .HasForeignKey(x => x.DeveloperTaskId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // Agent run step configuration
        modelBuilder.Entity<AgentRunStep>(entity =>
        {
            entity.ToTable("AgentRunSteps");

            entity.HasKey(x => x.Id);

            entity.Property(x => x.Name)
                .IsRequired()
                .HasMaxLength(200);

            entity.Property(x => x.Status)
                .IsRequired()
                .HasDefaultValue(
                    DevAssistant.Domain.Enums.AgentRunStepStatus.Pending);

            entity.Property(x => x.ResultSummary)
                .HasMaxLength(2000);

            entity.Property(x => x.ErrorMessage)
                .HasMaxLength(4000);

            entity.HasIndex(x => new
            {
                x.AgentRunId,
                x.SequenceNumber
            })
            .IsUnique();

            entity.HasOne(x => x.AgentRun)
                .WithMany(x => x.Steps)
                .HasForeignKey(x => x.AgentRunId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // Git publish history. Holds no credentials: the log is redacted
        // and the remote URL is stored without any user information.
        modelBuilder.Entity<GitPublishOperation>(entity =>
        {
            entity.ToTable("GitPublishOperations");

            entity.HasKey(x => x.Id);

            entity.Property(x => x.LocalPath)
                .IsRequired()
                .HasMaxLength(1000);

            entity.Property(x => x.RemoteUrl)
                .IsRequired()
                .HasMaxLength(2000);

            entity.Property(x => x.Branch)
                .IsRequired()
                .HasMaxLength(255);

            entity.Property(x => x.CommitMessage)
                .HasMaxLength(2000);

            entity.Property(x => x.CommitSha)
                .HasMaxLength(64);

            entity.Property(x => x.Status)
                .IsRequired()
                .HasDefaultValue(
                    DevAssistant.Domain.Enums.GitPublishStatus.Pending);

            entity.Property(x => x.Log)
                .HasMaxLength(8000);

            entity.Property(x => x.ErrorMessage)
                .HasMaxLength(4000);

            entity.HasIndex(x => x.StartedAtUtc);

            entity.HasIndex(x => x.DeveloperTaskId);

            entity.HasOne(x => x.DeveloperTask)
                .WithMany()
                .HasForeignKey(x => x.DeveloperTaskId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(x => x.Repository)
                .WithMany()
                .HasForeignKey(x => x.RepositoryId)
                .OnDelete(DeleteBehavior.SetNull);
        });
    }
}