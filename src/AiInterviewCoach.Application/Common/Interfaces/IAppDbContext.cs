using AiInterviewCoach.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace AiInterviewCoach.Application.Common.Interfaces;

public interface IAppDbContext
{
    DbSet<Candidate> Candidates { get; }
    DbSet<CandidateSkill> CandidateSkills { get; }
    DbSet<Resume> Resumes { get; }
    DbSet<JobDescription> JobDescriptions { get; }
    DbSet<InterviewSession> InterviewSessions { get; }
    DbSet<KnowledgeDocument> KnowledgeDocuments { get; }
    DbSet<InterviewReportRecord> InterviewReports { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
