namespace AiInterviewCoach.Application.Common.Interfaces;

/// <summary>
/// Abstraction for extracting plain text from PDF and Word (DOCX) documents.
/// </summary>
public interface IDocumentParserService
{
    Task<string> ExtractTextAsync(Stream fileStream, string contentType, string fileName, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<string>> ExtractPagesAsync(Stream fileStream, string contentType, string fileName, CancellationToken cancellationToken = default);
}
