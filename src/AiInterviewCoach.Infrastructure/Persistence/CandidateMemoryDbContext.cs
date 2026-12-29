using AiInterviewCoach.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace AiInterviewCoach.Infrastructure.Persistence;

/// <summary>
/// EF Core DbContext for candidate rolling-memory persistence.
/// Persisted in candidate_memory.db (SQLite).
/// Kept strictly isolated from primary business data.
/// </summary>
public sealed class CandidateMemoryDbContext : DbContext
{
    public CandidateMemoryDbContext(DbContextOptions<CandidateMemoryDbContext> options) : base(options) { }

    public DbSet<CandidateMemory> Memories => Set<CandidateMemory>();
    public DbSet<CandidateEvaluationMemory> EvaluationMemories => Set<CandidateEvaluationMemory>();
    public DbSet<CandidateTopicMemory> TopicMemories => Set<CandidateTopicMemory>();
    public DbSet<CandidateQuestionMemory> QuestionMemories => Set<CandidateQuestionMemory>();
    public DbSet<CandidateRecommendationMemory> RecommendationMemories => Set<CandidateRecommendationMemory>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<CandidateMemory>(entity =>
        {
            entity.HasKey(m => m.Id);
            entity.HasIndex(m => m.CandidateId).IsUnique();
            entity.HasIndex(m => m.Email);
            entity.Property(m => m.Email).IsRequired().HasMaxLength(256);
            entity.Property(m => m.SummaryNotes).HasMaxLength(8000);
        });

        modelBuilder.Entity<CandidateEvaluationMemory>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.CandidateId, e.InterviewId }).IsUnique();
            entity.HasIndex(e => new { e.CandidateId, e.EvaluationDate });
        });

        modelBuilder.Entity<CandidateTopicMemory>(entity =>
        {
            entity.HasKey(t => t.Id);
            entity.HasIndex(t => new { t.CandidateId, t.Technology }).IsUnique();
            entity.Property(t => t.Technology).IsRequired().HasMaxLength(100);
            entity.Property(t => t.Category).HasMaxLength(50);
            entity.Property(t => t.Trend).HasMaxLength(20);
            entity.Property(t => t.RecentScoresJson).HasMaxLength(500);
            entity.Ignore(t => t.RecentScores);
        });

        modelBuilder.Entity<CandidateQuestionMemory>(entity =>
        {
            entity.HasKey(q => q.Id);
            entity.HasIndex(q => new { q.CandidateId, q.AskedAt });
            entity.Property(q => q.QuestionId).IsRequired().HasMaxLength(128);
        });

        modelBuilder.Entity<CandidateRecommendationMemory>(entity =>
        {
            entity.HasKey(r => r.Id);
            entity.HasIndex(r => r.CandidateId);
            entity.Property(r => r.Text).IsRequired().HasMaxLength(1000);
        });
    }
}
