namespace AiInterviewCoach.Application.Common.Interfaces;

/// <summary>
/// Abstraction for secure resume file persistence.
/// </summary>
public interface IResumeStorageService
{
    Task<string> SaveResumeFileAsync(Guid candidateId, string originalFileName, Stream fileStream, CancellationToken cancellationToken = default);
    Task<Stream?> GetResumeFileStreamAsync(string storedFileName, CancellationToken cancellationToken = default);
    Task DeleteResumeFileAsync(string storedFileName, CancellationToken cancellationToken = default);
}
