using AiInterviewCoach.Application.Common.Interfaces;
using AiInterviewCoach.Application.Features.Candidates.DTOs;
using Microsoft.EntityFrameworkCore;

namespace AiInterviewCoach.Application.Features.Candidates.Queries.GetCandidateResume;

public record GetCandidateResumeQuery(Guid CandidateId);

public class GetCandidateResumeQueryHandler
{
    private readonly IAppDbContext _context;

    public GetCandidateResumeQueryHandler(IAppDbContext context)
    {
        _context = context;
    }

    public async Task<ResumeDto?> Handle(GetCandidateResumeQuery request, CancellationToken cancellationToken = default)
    {
        if (request.CandidateId == Guid.Empty)
            throw new ArgumentException("CandidateId cannot be empty.", nameof(request.CandidateId));

        var resume = await _context.Resumes
            .Where(r => r.CandidateId == request.CandidateId)
            .OrderByDescending(r => r.UploadedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (resume is null)
            return null;

        return new ResumeDto(
            resume.Id,
            resume.CandidateId,
            resume.FileName,
            resume.ContentType,
            resume.FileSizeBytes,
            resume.UploadedAt,
            resume.AnalyzedAt);
    }
}
