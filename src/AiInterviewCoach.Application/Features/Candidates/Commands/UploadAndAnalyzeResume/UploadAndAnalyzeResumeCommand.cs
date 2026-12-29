using AiInterviewCoach.Application.Common.Interfaces;
using AiInterviewCoach.Application.Features.Candidates.DTOs;
using AiInterviewCoach.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace AiInterviewCoach.Application.Features.Candidates.Commands.UploadAndAnalyzeResume;

public record UploadAndAnalyzeResumeCommand(
    Guid CandidateId,
    string FileName,
    string ContentType,
    long FileSizeBytes,
    Stream FileStream);

public class UploadAndAnalyzeResumeCommandHandler
{
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf",
        ".docx"
    };

    private const long MaxFileSizeBytes = 10 * 1024 * 1024; // 10 MB

    private readonly IAppDbContext _context;
    private readonly IResumeStorageService _storageService;
    private readonly IDocumentParserService _parserService;
    private readonly IResumeAnalysisService _analysisService;

    public UploadAndAnalyzeResumeCommandHandler(
        IAppDbContext context,
        IResumeStorageService storageService,
        IDocumentParserService parserService,
        IResumeAnalysisService analysisService)
    {
        _context = context;
        _storageService = storageService;
        _parserService = parserService;
        _analysisService = analysisService;
    }

    public async Task<UploadResumeResultDto> Handle(
        UploadAndAnalyzeResumeCommand command,
        CancellationToken cancellationToken = default)
    {
        if (command.CandidateId == Guid.Empty)
            throw new ArgumentException("CandidateId cannot be empty.", nameof(command.CandidateId));

        if (string.IsNullOrWhiteSpace(command.FileName))
            throw new ArgumentException("FileName cannot be empty.", nameof(command.FileName));

        var ext = Path.GetExtension(command.FileName);
        if (string.IsNullOrEmpty(ext) || !AllowedExtensions.Contains(ext))
        {
            throw new ArgumentException($"Invalid file type '{ext}'. Only PDF (.pdf) and Word (.docx) documents are supported.");
        }

        if (command.FileSizeBytes <= 0)
            throw new ArgumentException("File cannot be empty.");

        if (command.FileSizeBytes > MaxFileSizeBytes)
            throw new ArgumentException($"File size ({command.FileSizeBytes / 1024 / 1024} MB) exceeds maximum allowed limit of 10 MB.");

        var candidate = await _context.Candidates
            .Include(c => c.Skills)
            .Include(c => c.Resumes)
            .FirstOrDefaultAsync(c => c.Id == command.CandidateId, cancellationToken);

        if (candidate is null)
            throw new KeyNotFoundException($"Candidate with ID '{command.CandidateId}' was not found.");

        // 1. Securely save file to storage
        var storedFileName = await _storageService.SaveResumeFileAsync(
            candidate.Id,
            command.FileName,
            command.FileStream,
            cancellationToken);

        // 2. Parse text from document (rewind stream if needed)
        if (command.FileStream.CanSeek)
        {
            command.FileStream.Position = 0;
        }

        var extractedText = await _parserService.ExtractTextAsync(
            command.FileStream,
            command.ContentType,
            command.FileName,
            cancellationToken);

        if (string.IsNullOrWhiteSpace(extractedText))
        {
            throw new InvalidOperationException("Could not extract any readable text from the uploaded resume. Please verify the file is not empty or password-protected.");
        }

        // 3. Create Resume entity
        var resume = new Resume(
            candidate.Id,
            command.FileName,
            storedFileName,
            command.ContentType,
            command.FileSizeBytes);

        resume.RecordAnalysis(extractedText);
        _context.Resumes.Add(resume);

        // 4. Analyze resume via AI (with fallback loop)
        var analysis = await _analysisService.AnalyzeResumeTextAsync(extractedText, cancellationToken);

        // 5. Update Candidate Profile with extracted insights
        var fullName = !string.IsNullOrWhiteSpace(analysis.FullName) ? analysis.FullName : candidate.FullName;
        var experience = analysis.TotalExperienceYears ?? candidate.TotalExperienceYears;
        var summary = !string.IsNullOrWhiteSpace(analysis.Summary) ? analysis.Summary : candidate.Summary;
        var resumeEmail = !string.IsNullOrWhiteSpace(analysis.ResumeEmail) ? analysis.ResumeEmail : candidate.ResumeEmail;

        candidate.UpdateProfile(fullName, experience, summary, resumeEmail);

        // Merge extracted skills
        if (analysis.Skills.Count > 0)
        {
            foreach (var skill in analysis.Skills)
            {
                if (!string.IsNullOrWhiteSpace(skill.Name))
                {
                    candidate.AddSkill(skill.Name, skill.Years, skill.Level);
                }
            }
        }

        await _context.SaveChangesAsync(cancellationToken);

        var skillsDto = candidate.Skills
            .Select(s => new CandidateSkillDto(s.Id, s.Name, s.Years, s.Level))
            .ToList();

        var profileDto = new CandidateProfileDto(
            candidate.Id,
            candidate.VerifiedEmail,
            candidate.ResumeEmail,
            candidate.FullName,
            candidate.TotalExperienceYears,
            candidate.Summary,
            candidate.LastActiveAt,
            skillsDto);

        return new UploadResumeResultDto(
            resume.Id,
            resume.FileName,
            analysis,
            profileDto);
    }
}
