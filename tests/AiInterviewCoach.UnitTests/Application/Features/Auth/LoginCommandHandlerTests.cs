using AiInterviewCoach.Application.Common.Interfaces;
using AiInterviewCoach.Application.Features.Auth.Commands.Login;
using AiInterviewCoach.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AiInterviewCoach.UnitTests.Application.Features.Auth;

public class LoginCommandHandlerTests
{
    private readonly DbContextOptions<FakeDbContext> _options;

    public LoginCommandHandlerTests()
    {
        _options = new DbContextOptionsBuilder<FakeDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
    }

    private class FakeDbContext : DbContext, IAppDbContext
    {
        public FakeDbContext(DbContextOptions options) : base(options) { }
        public DbSet<Candidate> Candidates => Set<Candidate>();
        public DbSet<CandidateSkill> CandidateSkills => Set<CandidateSkill>();
        public DbSet<Resume> Resumes => Set<Resume>();
        public DbSet<JobDescription> JobDescriptions => Set<JobDescription>();
        public DbSet<InterviewSession> InterviewSessions => Set<InterviewSession>();
        public DbSet<KnowledgeDocument> KnowledgeDocuments => Set<KnowledgeDocument>();
        public DbSet<InterviewReportRecord> InterviewReports => Set<InterviewReportRecord>();
    }

    [Fact]
    public async Task Handle_WithValidNewEmail_CreatesCandidate()
    {
        // Arrange
        using var context = new FakeDbContext(_options);
        var handler = new LoginCommandHandler(context);
        var command = new LoginCommand("test@example.com");

        // Act
        var candidateId = await handler.Handle(command, CancellationToken.None);

        // Assert
        var candidate = await context.Candidates.FindAsync(candidateId);
        Assert.NotNull(candidate);
        Assert.Equal("test@example.com", candidate.Email);
    }

    [Fact]
    public async Task Handle_WithExistingEmail_ReturnsExistingCandidateId()
    {
        // Arrange
        var email = "existing@example.com";
        Guid existingId;
        using (var context = new FakeDbContext(_options))
        {
            var candidate = new Candidate(email);
            context.Candidates.Add(candidate);
            await context.SaveChangesAsync();
            existingId = candidate.Id;
        }

        using (var context = new FakeDbContext(_options))
        {
            var handler = new LoginCommandHandler(context);
            var command = new LoginCommand(email!);

            // Act
            var candidateId = await handler.Handle(command, CancellationToken.None);

            // Assert
            Assert.Equal(existingId, candidateId);
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(null)]
    public async Task Handle_WithEmptyEmail_ThrowsArgumentException(string? email)
    {
        // Arrange
        using var context = new FakeDbContext(_options);
        var handler = new LoginCommandHandler(context);
        var command = new LoginCommand(email!);

        // Act & Assert
        var exception = await Assert.ThrowsAsync<ArgumentException>(() => handler.Handle(command, CancellationToken.None));
        Assert.Equal("Email is required.", exception.Message);
    }

    [Theory]
    [InlineData("invalidemail")]
    [InlineData("test@")]
    [InlineData("@example.com")]
    [InlineData("test@example")]
    public async Task Handle_WithInvalidEmailFormat_ThrowsArgumentException(string email)
    {
        // Arrange
        using var context = new FakeDbContext(_options);
        var handler = new LoginCommandHandler(context);
        var command = new LoginCommand(email!);

        // Act & Assert
        var exception = await Assert.ThrowsAsync<ArgumentException>(() => handler.Handle(command, CancellationToken.None));
        Assert.Equal("Invalid email format.", exception.Message);
    }
}
