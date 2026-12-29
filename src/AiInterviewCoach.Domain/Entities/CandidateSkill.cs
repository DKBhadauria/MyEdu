using AiInterviewCoach.Domain.Common;

namespace AiInterviewCoach.Domain.Entities;

/// <summary>
/// Represents a technical skill associated with a candidate's profile.
/// </summary>
public sealed class CandidateSkill : Entity
{
    public Guid CandidateId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public int? Years { get; private set; }
    public string? Level { get; private set; } // Beginner, Intermediate, Advanced, Expert

    private CandidateSkill() { } // EF Core

    public CandidateSkill(Guid candidateId, string name, int? years = null, string? level = null)
    {
        Id = Guid.Empty; // Allow EF Core to identify this as a new entity to insert

        if (candidateId == Guid.Empty)
            throw new ArgumentException("CandidateId cannot be empty.", nameof(candidateId));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Skill name cannot be empty.", nameof(name));

        CandidateId = candidateId;
        Name = name.Trim();
        Years = years;
        Level = level?.Trim();
    }

    public void Update(int? years, string? level)
    {
        Years = years;
        Level = level?.Trim();
        MarkUpdated();
    }
}
