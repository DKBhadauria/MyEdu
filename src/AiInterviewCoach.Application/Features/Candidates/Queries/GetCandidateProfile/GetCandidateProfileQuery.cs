using AiInterviewCoach.Application.Common.Interfaces;
using AiInterviewCoach.Application.Features.Candidates.DTOs;
using Microsoft.EntityFrameworkCore;

namespace AiInterviewCoach.Application.Features.Candidates.Queries.GetCandidateProfile;

public record GetCandidateProfileQuery(Guid CandidateId);

public class GetCandidateProfileQueryHandler
{
    private readonly IAppDbContext _context;

    public GetCandidateProfileQueryHandler(IAppDbContext context)
    {
        _context = context;
    }

    public async Task<CandidateProfileDto?> Handle(GetCandidateProfileQuery request, CancellationToken cancellationToken = default)
    {
        if (request.CandidateId == Guid.Empty)
            throw new ArgumentException("CandidateId cannot be empty.", nameof(request.CandidateId));

        var candidate = await _context.Candidates
            .Include(c => c.Skills)
            .FirstOrDefaultAsync(c => c.Id == request.CandidateId, cancellationToken);

        if (candidate is null)
            return null;

        var skillsDto = candidate.Skills
            .Select(s => new CandidateSkillDto(s.Id, s.Name, s.Years, s.Level))
            .ToList();

        return new CandidateProfileDto(
            candidate.Id,
            candidate.VerifiedEmail,
            candidate.ResumeEmail,
            candidate.FullName,
            candidate.TotalExperienceYears,
            candidate.Summary,
            candidate.LastActiveAt,
            skillsDto);
    }
}

