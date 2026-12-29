using AiInterviewCoach.Application.Common.Interfaces;

namespace AiInterviewCoach.Application.Features.Candidates.DTOs;

public record ResumeDto(
    Guid Id,
    Guid CandidateId,
    string FileName,
    string ContentType,
    long FileSizeBytes,
    DateTime UploadedAt,
    DateTime? AnalyzedAt);

public record UploadResumeResultDto(
    Guid ResumeId,
    string FileName,
    ResumeAnalysisResult Analysis,
    CandidateProfileDto UpdatedProfile);
