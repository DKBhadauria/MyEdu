using AiInterviewCoach.Application.Features.Candidates.Commands.UpdateCandidateProfile;
using AiInterviewCoach.Application.Features.Candidates.DTOs;
using AiInterviewCoach.Application.Features.Candidates.Queries.GetCandidateProfile;
using AiInterviewCoach.Domain.Entities;
using AiInterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AiInterviewCoach.UnitTests.Application.Features.Candidates;

public class CandidateProfileHandlerTests : IAsyncLifetime
{
    private readonly string _dbName = $"test_candidate_{Guid.NewGuid():N}.db";
    private readonly DbContextOptions<AppDbContext> _options;

    public CandidateProfileHandlerTests()
    {
        _options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite($"Data Source={_dbName}")
            .Options;
    }

    public async Task InitializeAsync()
    {
        using var context = new AppDbContext(_options);
        await context.Database.EnsureCreatedAsync();
    }

    public async Task DisposeAsync()
    {
        using var context = new AppDbContext(_options);
        await context.Database.EnsureDeletedAsync();
    }

    [Fact]
    public async Task GetCandidateProfile_ReturnsProfile_WhenCandidateExists()
    {
        // Arrange
        Guid candidateId;
        using (var context = new AppDbContext(_options))
        {
            var candidate = new Candidate("jane@example.com", "Jane Doe");
            candidate.UpdateProfile("Jane Doe", 6, "Senior Backend Dev", "resume.jane@example.com");
            candidate.AddSkill("C#", 6, "Advanced");
            context.Candidates.Add(candidate);
            await context.SaveChangesAsync();
            candidateId = candidate.Id;
        }

        using (var context = new AppDbContext(_options))
        {
            var handler = new GetCandidateProfileQueryHandler(context);

            // Act
            var profile = await handler.Handle(new GetCandidateProfileQuery(candidateId));

            // Assert
            Assert.NotNull(profile);
            Assert.Equal(candidateId, profile.CandidateId);
            Assert.Equal("jane@example.com", profile.VerifiedEmail);
            Assert.Equal("resume.jane@example.com", profile.ResumeEmail);
            Assert.Equal("Jane Doe", profile.FullName);
            Assert.Equal(6, profile.TotalExperienceYears);
            Assert.Single(profile.Skills);
            Assert.Equal("C#", profile.Skills.First().Name);
        }
    }

    [Fact]
    public async Task GetCandidateProfile_ReturnsNull_WhenCandidateNotFound()
    {
        using var context = new AppDbContext(_options);
        var handler = new GetCandidateProfileQueryHandler(context);

        var profile = await handler.Handle(new GetCandidateProfileQuery(Guid.NewGuid()));
        Assert.Null(profile);
    }

    [Fact]
    public async Task GetCandidateProfile_Throws_WhenIdIsEmpty()
    {
        using var context = new AppDbContext(_options);
        var handler = new GetCandidateProfileQueryHandler(context);

        await Assert.ThrowsAsync<ArgumentException>(() => handler.Handle(new GetCandidateProfileQuery(Guid.Empty)));
    }

    [Fact]
    public async Task UpdateCandidateProfile_UpdatesProfileAndSkillsSuccessfully()
    {
        // Arrange
        Guid candidateId;
        using (var context = new AppDbContext(_options))
        {
            var candidate = new Candidate("dev@example.com", "Old Name");
            context.Candidates.Add(candidate);
            await context.SaveChangesAsync();
            candidateId = candidate.Id;
        }

        using (var context = new AppDbContext(_options))
        {
            var handler = new UpdateCandidateProfileCommandHandler(context);
            var command = new UpdateCandidateProfileCommand(
                candidateId,
                "New Name",
                7,
                "Updated Summary",
                "resume@example.com",
                new List<SkillInputDto>
                {
                    new("C#", 7, "Expert"),
                    new("Azure", 4, "Advanced")
                });

            // Act
            var profile = await handler.Handle(command);

            // Assert
            Assert.NotNull(profile);
            Assert.Equal("New Name", profile.FullName);
            Assert.Equal(7, profile.TotalExperienceYears);
            Assert.Equal("Updated Summary", profile.Summary);
            Assert.Equal("resume@example.com", profile.ResumeEmail);
            Assert.Equal(2, profile.Skills.Count);
        }
    }

    [Fact]
    public async Task UpdateCandidateProfile_ThrowsOnInvalidExperienceYears()
    {
        using var context = new AppDbContext(_options);
        var handler = new UpdateCandidateProfileCommandHandler(context);

        var command = new UpdateCandidateProfileCommand(Guid.NewGuid(), "Name", -5, null, null, null);
        await Assert.ThrowsAsync<ArgumentException>(() => handler.Handle(command));
    }

    [Fact]
    public async Task UpdateCandidateProfile_ThrowsOnInvalidResumeEmail()
    {
        using var context = new AppDbContext(_options);
        var handler = new UpdateCandidateProfileCommandHandler(context);

        var command = new UpdateCandidateProfileCommand(Guid.NewGuid(), "Name", 5, null, "invalid-email-format", null);
        await Assert.ThrowsAsync<ArgumentException>(() => handler.Handle(command));
    }

    [Fact]
    public async Task UpdateCandidateProfile_IsolatesCandidateData()
    {
        // Arrange: create two candidates
        Guid candidate1Id;
        Guid candidate2Id;
        using (var context = new AppDbContext(_options))
        {
            var c1 = new Candidate("user1@example.com", "User One");
            var c2 = new Candidate("user2@example.com", "User Two");
            context.Candidates.AddRange(c1, c2);
            await context.SaveChangesAsync();
            candidate1Id = c1.Id;
            candidate2Id = c2.Id;
        }

        using (var context = new AppDbContext(_options))
        {
            var handler = new UpdateCandidateProfileCommandHandler(context);

            // Act: update Candidate 1 only
            await handler.Handle(new UpdateCandidateProfileCommand(
                candidate1Id,
                "Updated User One",
                10,
                "Architect",
                null,
                null));
        }

        // Assert: Candidate 2 remains completely unchanged
        using (var context = new AppDbContext(_options))
        {
            var c2 = await context.Candidates.FindAsync(candidate2Id);
            Assert.NotNull(c2);
            Assert.Equal("User Two", c2.FullName);
            Assert.Null(c2.TotalExperienceYears);
        }
    }
}
