using AiInterviewCoach.Domain.Entities;
using Xunit;

namespace AiInterviewCoach.UnitTests.Domain;

public class CandidateProfileTests
{
    [Fact]
    public void Candidate_VerifiedEmail_MatchesEmail()
    {
        var candidate = new Candidate("dev@test.com", "Dev User");

        Assert.Equal("dev@test.com", candidate.Email);
        Assert.Equal("dev@test.com", candidate.VerifiedEmail);
        Assert.Null(candidate.ResumeEmail);
    }

    [Fact]
    public void UpdateProfile_UpdatesAllFieldsIncludingResumeEmail()
    {
        var candidate = new Candidate("dev@test.com");

        candidate.UpdateProfile("Jane Developer", 8, "Senior Full Stack Architect", "resume.jane@example.com");

        Assert.Equal("Jane Developer", candidate.FullName);
        Assert.Equal(8, candidate.TotalExperienceYears);
        Assert.Equal("Senior Full Stack Architect", candidate.Summary);
        Assert.Equal("resume.jane@example.com", candidate.ResumeEmail);
        Assert.NotNull(candidate.UpdatedAt);
    }

    [Fact]
    public void AddSkill_AddsNewSkill_OrUpdatesExistingSkill()
    {
        var candidate = new Candidate("dev@test.com");

        candidate.AddSkill("C#", 5, "Advanced");
        Assert.Single(candidate.Skills);
        Assert.Equal("C#", candidate.Skills.First().Name);
        Assert.Equal(5, candidate.Skills.First().Years);
        Assert.Equal("Advanced", candidate.Skills.First().Level);

        // Updating existing skill
        candidate.AddSkill("c#", 6, "Expert");
        Assert.Single(candidate.Skills);
        Assert.Equal(6, candidate.Skills.First().Years);
        Assert.Equal("Expert", candidate.Skills.First().Level);
    }

    [Fact]
    public void RemoveSkill_RemovesSkillByNameCaseInsensitively()
    {
        var candidate = new Candidate("dev@test.com");
        candidate.AddSkill("Docker", 3, "Intermediate");
        candidate.AddSkill("Kubernetes", 2, "Beginner");

        Assert.Equal(2, candidate.Skills.Count);

        candidate.RemoveSkill("docker");
        Assert.Single(candidate.Skills);
        Assert.Equal("Kubernetes", candidate.Skills.First().Name);
    }

    [Fact]
    public void SetSkills_ReplacesExistingSkills()
    {
        var candidate = new Candidate("dev@test.com");
        candidate.AddSkill("Java", 2, "Beginner");

        candidate.SetSkills(new (string, int?, string?)[]
        {
            ("C#", 5, "Advanced"),
            (".NET", 5, "Advanced")
        });

        Assert.Equal(2, candidate.Skills.Count);
        Assert.Contains(candidate.Skills, s => s.Name == "C#");
        Assert.Contains(candidate.Skills, s => s.Name == ".NET");
        Assert.DoesNotContain(candidate.Skills, s => s.Name == "Java");
    }

    [Fact]
    public void CandidateSkill_Constructor_ThrowsOnEmptyNameOrCandidateId()
    {
        Assert.Throws<ArgumentException>(() => new CandidateSkill(Guid.Empty, "C#"));
        Assert.Throws<ArgumentException>(() => new CandidateSkill(Guid.NewGuid(), ""));
    }
}
