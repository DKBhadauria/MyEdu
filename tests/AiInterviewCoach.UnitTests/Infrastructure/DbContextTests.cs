using AiInterviewCoach.Domain.Entities;
using AiInterviewCoach.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AiInterviewCoach.UnitTests.Infrastructure;

public class DbContextTests
{
    [Fact]
    public async Task AppDbContext_CanAddAndRetrieveCandidate()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite($"Data Source=test_app_{Guid.NewGuid():N}.db")
            .Options;

        using (var context = new AppDbContext(options))
        {
            await context.Database.EnsureCreatedAsync();

            var candidate = new Candidate("test.user@example.com", "Test User");
            candidate.UpdateProfile("Test User", 5, "Experienced .NET engineer");

            context.Candidates.Add(candidate);
            await context.SaveChangesAsync();
        }

        using (var context = new AppDbContext(options))
        {
            var saved = await context.Candidates.FirstOrDefaultAsync(c => c.Email == "test.user@example.com");

            saved.Should().NotBeNull();
            saved!.FullName.Should().Be("Test User");
            saved.TotalExperienceYears.Should().Be(5);
            saved.Summary.Should().Be("Experienced .NET engineer");

            await context.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    public async Task CandidateMemoryDbContext_CanAddAndRetrieveMemory()
    {
        var candidateId = Guid.NewGuid();
        var options = new DbContextOptionsBuilder<CandidateMemoryDbContext>()
            .UseSqlite($"Data Source=test_memory_{Guid.NewGuid():N}.db")
            .Options;

        using (var context = new CandidateMemoryDbContext(options))
        {
            await context.Database.EnsureCreatedAsync();

            var memory = new CandidateMemory(candidateId, "test.user@example.com", "Initial memory notes");
            context.Memories.Add(memory);
            await context.SaveChangesAsync();
        }

        using (var context = new CandidateMemoryDbContext(options))
        {
            var saved = await context.Memories.FirstOrDefaultAsync(m => m.CandidateId == candidateId);

            saved.Should().NotBeNull();
            saved!.Email.Should().Be("test.user@example.com");
            saved.SummaryNotes.Should().Be("Initial memory notes");

            await context.Database.EnsureDeletedAsync();
        }
    }
}
