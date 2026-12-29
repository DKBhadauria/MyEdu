using System.Text;
using AiInterviewCoach.Application.Common.Interfaces;
using AiInterviewCoach.Application.Features.Candidates.Commands.UploadAndAnalyzeResume;
using AiInterviewCoach.Application.Features.Candidates.DTOs;
using AiInterviewCoach.Domain.Entities;
using AiInterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Moq;
using Xunit;

namespace AiInterviewCoach.UnitTests.Application.Features.Candidates;

public class UploadAndAnalyzeResumeCommandHandlerTests : IAsyncLifetime
{
    private readonly string _dbName = $"test_resume_{Guid.NewGuid():N}.db";
    private readonly DbContextOptions<AppDbContext> _options;

    public UploadAndAnalyzeResumeCommandHandlerTests()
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
    public async Task Handle_WithValidPdfResume_UploadsStoresParsesAndUpdatesCandidateProfile()
    {
        // Arrange
        Guid candidateId;
        using (var context = new AppDbContext(_options))
        {
            var candidate = new Candidate("verified.candidate@example.com");
            context.Candidates.Add(candidate);
            await context.SaveChangesAsync();
            candidateId = candidate.Id;
        }

        var mockStorage = new Mock<IResumeStorageService>();
        mockStorage.Setup(s => s.SaveResumeFileAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Stream>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("stored_resume_guid.pdf");

        var mockParser = new Mock<IDocumentParserService>();
        mockParser.Setup(p => p.ExtractTextAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("Resume Content: John Developer, email: john.dev@resume.com, 7 years in C# and Azure.");

        var mockAnalysis = new Mock<IResumeAnalysisService>();
        mockAnalysis.Setup(a => a.AnalyzeResumeTextAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ResumeAnalysisResult(
                FullName: "John Developer",
                ResumeEmail: "john.dev@resume.com",
                TotalExperienceYears: 7,
                Summary: "Full-Stack Cloud Architect",
                Skills: new List<SkillInputDto>
                {
                    new("C#", 7, "Expert"),
                    new("Azure", 5, "Advanced")
                }));

        using (var context = new AppDbContext(_options))
        {
            var handler = new UploadAndAnalyzeResumeCommandHandler(
                context,
                mockStorage.Object,
                mockParser.Object,
                mockAnalysis.Object);

            using var stream = new MemoryStream(Encoding.UTF8.GetBytes("Fake PDF content"));

            var command = new UploadAndAnalyzeResumeCommand(
                candidateId,
                "resume.pdf",
                "application/pdf",
                stream.Length,
                stream);

            // Act
            var result = await handler.Handle(command);

            // Assert
            Assert.NotNull(result);
            Assert.Equal("resume.pdf", result.FileName);
            Assert.Equal("John Developer", result.UpdatedProfile.FullName);
            Assert.Equal("verified.candidate@example.com", result.UpdatedProfile.VerifiedEmail);
            Assert.Equal("john.dev@resume.com", result.UpdatedProfile.ResumeEmail);
            Assert.Equal(7, result.UpdatedProfile.TotalExperienceYears);
            Assert.Equal(2, result.UpdatedProfile.Skills.Count);

            // Verify database state
            var savedCandidate = await context.Candidates
                .Include(c => c.Skills)
                .Include(c => c.Resumes)
                .FirstOrDefaultAsync(c => c.Id == candidateId);

            Assert.NotNull(savedCandidate);
            Assert.Equal("john.dev@resume.com", savedCandidate.ResumeEmail);
            Assert.Single(savedCandidate.Resumes);
            Assert.Equal("stored_resume_guid.pdf", savedCandidate.Resumes.First().StoredFileName);
        }
    }

    [Theory]
    [InlineData("script.exe")]
    [InlineData("malware.bat")]
    [InlineData("image.png")]
    public async Task Handle_WithInvalidFileType_ThrowsArgumentException(string fileName)
    {
        using var context = new AppDbContext(_options);
        var handler = new UploadAndAnalyzeResumeCommandHandler(
            context,
            Mock.Of<IResumeStorageService>(),
            Mock.Of<IDocumentParserService>(),
            Mock.Of<IResumeAnalysisService>());

        using var stream = new MemoryStream(new byte[] { 1, 2, 3 });
        var command = new UploadAndAnalyzeResumeCommand(
            Guid.NewGuid(),
            fileName,
            "application/octet-stream",
            stream.Length,
            stream);

        await Assert.ThrowsAsync<ArgumentException>(() => handler.Handle(command));
    }

    [Fact]
    public async Task Handle_WithZeroLengthFile_ThrowsArgumentException()
    {
        using var context = new AppDbContext(_options);
        var handler = new UploadAndAnalyzeResumeCommandHandler(
            context,
            Mock.Of<IResumeStorageService>(),
            Mock.Of<IDocumentParserService>(),
            Mock.Of<IResumeAnalysisService>());

        using var emptyStream = new MemoryStream();
        var command = new UploadAndAnalyzeResumeCommand(
            Guid.NewGuid(),
            "empty.pdf",
            "application/pdf",
            0,
            emptyStream);

        await Assert.ThrowsAsync<ArgumentException>(() => handler.Handle(command));
    }

    [Fact]
    public async Task Handle_WhenCandidateDoesNotExist_ThrowsKeyNotFoundException()
    {
        using var context = new AppDbContext(_options);
        var handler = new UploadAndAnalyzeResumeCommandHandler(
            context,
            Mock.Of<IResumeStorageService>(),
            Mock.Of<IDocumentParserService>(),
            Mock.Of<IResumeAnalysisService>());

        using var stream = new MemoryStream(new byte[] { 1, 2, 3 });
        var command = new UploadAndAnalyzeResumeCommand(
            Guid.NewGuid(),
            "resume.pdf",
            "application/pdf",
            stream.Length,
            stream);

        await Assert.ThrowsAsync<KeyNotFoundException>(() => handler.Handle(command));
    }
}
