using AiInterviewCoach.Application.Common.Interfaces;
using Microsoft.Extensions.Configuration;

namespace AiInterviewCoach.Infrastructure.Storage;

public class LocalResumeStorageService : IResumeStorageService
{
    private readonly string _storageDirectory;

    public LocalResumeStorageService(IConfiguration configuration)
    {
        var configuredPath = configuration["Storage:ResumeDirectory"] ?? "App_Data/Resumes";
        _storageDirectory = Path.GetFullPath(configuredPath);

        if (!Directory.Exists(_storageDirectory))
        {
            Directory.CreateDirectory(_storageDirectory);
        }
    }

    public async Task<string> SaveResumeFileAsync(
        Guid candidateId,
        string originalFileName,
        Stream fileStream,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(fileStream);

        var safeFileName = Path.GetFileName(originalFileName);
        var storedFileName = $"{candidateId:N}_{Guid.NewGuid():N}_{safeFileName}";
        var destinationPath = Path.Combine(_storageDirectory, storedFileName);

        using (var destinationStream = new FileStream(destinationPath, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            await fileStream.CopyToAsync(destinationStream, cancellationToken);
        }

        return storedFileName;
    }

    public Task<Stream?> GetResumeFileStreamAsync(
        string storedFileName,
        CancellationToken cancellationToken = default)
    {
        var safeFileName = Path.GetFileName(storedFileName);
        var fullPath = Path.Combine(_storageDirectory, safeFileName);

        if (!File.Exists(fullPath))
        {
            return Task.FromResult<Stream?>(null);
        }

        Stream stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        return Task.FromResult<Stream?>(stream);
    }

    public Task DeleteResumeFileAsync(
        string storedFileName,
        CancellationToken cancellationToken = default)
    {
        var safeFileName = Path.GetFileName(storedFileName);
        var fullPath = Path.Combine(_storageDirectory, safeFileName);

        if (File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }

        return Task.CompletedTask;
    }
}
