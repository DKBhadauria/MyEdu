using System.Text.RegularExpressions;
using AiInterviewCoach.Application.Common.Interfaces;
using AiInterviewCoach.Application.Features.Candidates.DTOs;
using Microsoft.EntityFrameworkCore;

namespace AiInterviewCoach.Application.Features.Candidates.Commands.UpdateCandidateProfile;

public record UpdateCandidateProfileCommand(
    Guid CandidateId,
    string? FullName,
    int? TotalExperienceYears,
    string? Summary,
    string? ResumeEmail,
    List<SkillInputDto>? Skills);

public class UpdateCandidateProfileCommandHandler
{
    private readonly IAppDbContext _context;

    public UpdateCandidateProfileCommandHandler(IAppDbContext context)
    {
        _context = context;
    }

    public async Task<CandidateProfileDto> Handle(UpdateCandidateProfileCommand command, CancellationToken cancellationToken = default)
    {
        if (command.CandidateId == Guid.Empty)
            throw new ArgumentException("CandidateId cannot be empty.", nameof(command.CandidateId));

        if (command.TotalExperienceYears is < 0 or > 70)
            throw new ArgumentException("Experience years must be between 0 and 70.");

        if (!string.IsNullOrWhiteSpace(command.ResumeEmail))
        {
            var emailRegex = new Regex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
            if (!emailRegex.IsMatch(command.ResumeEmail.Trim()))
                throw new ArgumentException("Invalid resume email format.");
        }

        var candidate = await _context.Candidates
            .Include(c => c.Skills)
            .FirstOrDefaultAsync(c => c.Id == command.CandidateId, cancellationToken);

        if (candidate is null)
            throw new KeyNotFoundException($"Candidate with ID '{command.CandidateId}' was not found.");

        candidate.UpdateProfile(
            command.FullName,
            command.TotalExperienceYears,
            command.Summary,
            command.ResumeEmail);

        if (command.Skills is not null)
        {
            var mappedSkills = command.Skills
                .Where(s => !string.IsNullOrWhiteSpace(s.Name))
                .Select(s => (s.Name.Trim(), s.Years, s.Level));

            candidate.SetSkills(mappedSkills);
        }

        await _context.SaveChangesAsync(cancellationToken);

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

