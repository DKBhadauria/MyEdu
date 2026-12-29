using AiInterviewCoach.Domain.Common;

namespace AiInterviewCoach.Domain.Entities;

/// <summary>
/// Primary Candidate entity stored in the application database.
/// Identity is anchored to a unique verified or resume-extracted email.
/// </summary>
public sealed class Candidate : AggregateRoot
{
    private readonly List<CandidateSkill> _skills = [];
    private readonly List<Resume> _resumes = [];
    private readonly List<JobDescription> _jobDescriptions = [];

    public string Email { get; private set; } = string.Empty;
    public string VerifiedEmail => Email;
    public string? ResumeEmail { get; private set; }
    public string? FullName { get; private set; }
    public int? TotalExperienceYears { get; private set; }
    public string? Summary { get; private set; }
    public DateTime? LastActiveAt { get; private set; }

    public IReadOnlyCollection<CandidateSkill> Skills => _skills.AsReadOnly();
    public IReadOnlyCollection<Resume> Resumes => _resumes.AsReadOnly();
    public IReadOnlyCollection<JobDescription> JobDescriptions => _jobDescriptions.AsReadOnly();

    private Candidate() { } // EF Core

    public Candidate(string email, string? fullName = null)
    {
        if (string.IsNullOrWhiteSpace(email))
            throw new ArgumentException("Email cannot be empty.", nameof(email));

        Email = email.Trim().ToLowerInvariant();
        FullName = fullName?.Trim();
        LastActiveAt = DateTime.UtcNow;
    }

    public void UpdateProfile(string? fullName, int? totalExperienceYears, string? summary, string? resumeEmail = null)
    {
        FullName = fullName?.Trim();
        TotalExperienceYears = totalExperienceYears;
        Summary = summary?.Trim();
        if (resumeEmail is not null)
        {
            ResumeEmail = string.IsNullOrWhiteSpace(resumeEmail) ? null : resumeEmail.Trim().ToLowerInvariant();
        }
        LastActiveAt = DateTime.UtcNow;
        MarkUpdated();
    }

    public void UpdateResumeEmail(string? resumeEmail)
    {
        ResumeEmail = string.IsNullOrWhiteSpace(resumeEmail) ? null : resumeEmail.Trim().ToLowerInvariant();
        LastActiveAt = DateTime.UtcNow;
        MarkUpdated();
    }

    public void AddResume(Resume resume)
    {
        ArgumentNullException.ThrowIfNull(resume);
        _resumes.Add(resume);
        LastActiveAt = DateTime.UtcNow;
        MarkUpdated();
    }

    public void AddJobDescription(JobDescription jobDescription)
    {
        ArgumentNullException.ThrowIfNull(jobDescription);
        _jobDescriptions.Add(jobDescription);
        LastActiveAt = DateTime.UtcNow;
        MarkUpdated();
    }

    public void AddSkill(string name, int? years = null, string? level = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Skill name cannot be empty.", nameof(name));

        var trimmedName = name.Trim();
        var existing = _skills.FirstOrDefault(s => s.Name.Equals(trimmedName, StringComparison.OrdinalIgnoreCase));
        if (existing != null)
        {
            existing.Update(years, level);
        }
        else
        {
            _skills.Add(new CandidateSkill(Id, trimmedName, years, level));
        }
        MarkUpdated();
    }

    public void RemoveSkill(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return;

        var trimmedName = name.Trim();
        var existing = _skills.FirstOrDefault(s => s.Name.Equals(trimmedName, StringComparison.OrdinalIgnoreCase));
        if (existing != null)
        {
            _skills.Remove(existing);
            MarkUpdated();
        }
    }

    public void ClearSkills()
    {
        _skills.Clear();
        MarkUpdated();
    }

    public void SetSkills(IEnumerable<(string Name, int? Years, string? Level)> skills)
    {
        var skillList = skills.ToList();
        
        // Remove skills that are no longer present
        var toRemove = _skills
            .Where(existing => !skillList.Any(s => s.Name.Equals(existing.Name, StringComparison.OrdinalIgnoreCase)))
            .ToList();

        foreach (var rem in toRemove)
        {
            _skills.Remove(rem);
        }

        // Add or update skills
        foreach (var skill in skillList)
        {
            AddSkill(skill.Name, skill.Years, skill.Level);
        }

        MarkUpdated();
    }

    public void RecordActivity()
    {
        LastActiveAt = DateTime.UtcNow;
        MarkUpdated();
    }
}
