using AiInterviewCoach.Application.Common.Interfaces;
using AiInterviewCoach.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace AiInterviewCoach.Infrastructure.Persistence;

/// <summary>
/// Primary EF Core DbContext for all application business data.
/// Persisted in aiinterviewcoach.db (SQLite).
/// </summary>
public sealed class AppDbContext : DbContext, IAppDbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Candidate> Candidates => Set<Candidate>();
    public DbSet<CandidateSkill> CandidateSkills => Set<CandidateSkill>();
    public DbSet<Resume> Resumes => Set<Resume>();
    public DbSet<JobDescription> JobDescriptions => Set<JobDescription>();
    public DbSet<InterviewSession> InterviewSessions => Set<InterviewSession>();
    public DbSet<KnowledgeDocument> KnowledgeDocuments => Set<KnowledgeDocument>();
    public DbSet<InterviewReportRecord> InterviewReports => Set<InterviewReportRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Candidate>(entity =>
        {
            entity.HasKey(c => c.Id);
            entity.HasIndex(c => c.Email).IsUnique();
            entity.Property(c => c.Email).IsRequired().HasMaxLength(256);
            entity.Property(c => c.ResumeEmail).HasMaxLength(256);
            entity.Property(c => c.FullName).HasMaxLength(256);
            entity.Property(c => c.Summary).HasMaxLength(4000);

            entity.HasMany(c => c.Skills)
                  .WithOne()
                  .HasForeignKey(s => s.CandidateId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.Navigation(c => c.Skills).UsePropertyAccessMode(PropertyAccessMode.Field);

            entity.HasMany(c => c.Resumes)
                  .WithOne()
                  .HasForeignKey(r => r.CandidateId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.Navigation(c => c.Resumes).UsePropertyAccessMode(PropertyAccessMode.Field);

            entity.HasMany(c => c.JobDescriptions)
                  .WithOne()
                  .HasForeignKey(j => j.CandidateId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.Navigation(c => c.JobDescriptions).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<CandidateSkill>(entity =>
        {
            entity.HasKey(s => s.Id);
            entity.Property(s => s.Name).IsRequired().HasMaxLength(100);
            entity.Property(s => s.Level).HasMaxLength(50);
            entity.HasIndex(s => new { s.CandidateId, s.Name }).IsUnique();
        });

        modelBuilder.Entity<Resume>(entity =>
        {
            entity.HasKey(r => r.Id);
            entity.Property(r => r.FileName).IsRequired().HasMaxLength(256);
            entity.Property(r => r.StoredFileName).IsRequired().HasMaxLength(512);
            entity.Property(r => r.ContentType).IsRequired().HasMaxLength(128);
            entity.HasIndex(r => r.CandidateId);
        });

        modelBuilder.Entity<JobDescription>(entity =>
        {
            entity.HasKey(j => j.Id);
            entity.Property(j => j.Title).IsRequired().HasMaxLength(256);
            entity.Property(j => j.Company).HasMaxLength(256);
            entity.Property(j => j.Role).HasMaxLength(256);
            entity.HasIndex(j => j.CandidateId);
        });

        modelBuilder.Entity<InterviewSession>(entity =>
        {
            entity.HasKey(s => s.Id);
            entity.Property(s => s.Mode).HasConversion<string>().HasMaxLength(50);
            entity.Property(s => s.Status).HasConversion<string>().HasMaxLength(50);
            entity.Property(s => s.FocusTechnology).HasMaxLength(100);
            entity.HasIndex(s => new { s.CandidateId, s.StartedAt });
            entity.HasOne<Candidate>().WithMany().HasForeignKey(s => s.CandidateId).OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(s => s.Questions).WithOne().HasForeignKey(q => q.InterviewSessionId).OnDelete(DeleteBehavior.Cascade);
            entity.Navigation(s => s.Questions).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<InterviewSessionQuestion>(entity =>
        {
            entity.HasKey(q => q.Id);
            entity.Property(q => q.QuestionId).IsRequired().HasMaxLength(128);
            entity.Property(q => q.Technology).IsRequired().HasMaxLength(100);
            entity.Property(q => q.Category).IsRequired().HasMaxLength(50);
            entity.Property(q => q.Difficulty).IsRequired().HasMaxLength(50);
            entity.Property(q => q.Text).IsRequired().HasMaxLength(4000);
            entity.Property(q => q.AnswerText).HasMaxLength(8000);
            entity.Property(q => q.CodingProblemJson).HasMaxLength(8000);
            entity.Ignore(q => q.Coding);
            entity.Ignore(q => q.ExpectedTopics);
            entity.Ignore(q => q.FollowUpTopics);
            entity.HasIndex(q => new { q.InterviewSessionId, q.SortKey });
        });

        modelBuilder.Entity<KnowledgeDocument>(entity =>
        {
            entity.HasKey(d => d.Id);
            entity.Property(d => d.FileName).IsRequired().HasMaxLength(256);
            entity.Property(d => d.Title).IsRequired().HasMaxLength(256);
            entity.Property(d => d.Technology).HasMaxLength(100);
            entity.Property(d => d.SourceUrl).HasMaxLength(1000);
            entity.Property(d => d.ContentHash).IsRequired().HasMaxLength(64);
            entity.HasIndex(d => new { d.OwnerCandidateId, d.ContentHash });
            entity.HasMany(d => d.Chunks).WithOne().HasForeignKey(c => c.KnowledgeDocumentId).OnDelete(DeleteBehavior.Cascade);
            entity.Navigation(d => d.Chunks).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<KnowledgeChunk>(entity =>
        {
            entity.HasKey(c => c.Id);
            entity.Property(c => c.Text).IsRequired().HasMaxLength(4000);
            entity.Property(c => c.Section).HasMaxLength(256);
            entity.Property(c => c.Technology).HasMaxLength(100);
            entity.HasIndex(c => new { c.KnowledgeDocumentId, c.ChunkIndex });
        });

        modelBuilder.Entity<InterviewReportRecord>(entity =>
        {
            entity.HasKey(r => r.Id);
            entity.HasIndex(r => r.InterviewSessionId).IsUnique();
            entity.HasIndex(r => new { r.CandidateId, r.GeneratedAt });
            entity.Property(r => r.ReportJson).IsRequired();
            entity.HasOne<InterviewSession>().WithMany().HasForeignKey(r => r.InterviewSessionId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Candidate>().WithMany().HasForeignKey(r => r.CandidateId).OnDelete(DeleteBehavior.NoAction);
        });
    }
}
