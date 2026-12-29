using DevAssistant.Application.Abstractions;
using DevAssistant.Application.Models;
using DevAssistant.Domain.Entities;
using DevAssistant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DevAssistant.Infrastructure.Services;

public class ApplicationSettingsService : IApplicationSettingsService
{
    private const string DisplayNameKey = "Application.DisplayName";
    private const string DefaultDisplayName = "DevAssistant";

    private readonly DevAssistantDbContext _dbContext;

    public ApplicationSettingsService(DevAssistantDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<ApplicationSettingsDto> GetAsync(
        CancellationToken cancellationToken = default)
    {
        var setting = await _dbContext.AppSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.Key == DisplayNameKey,
                cancellationToken);

        return new ApplicationSettingsDto(
            setting?.Value ?? DefaultDisplayName);
    }

    public async Task UpdateAsync(
        string displayName,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(displayName))
        {
            throw new ArgumentException(
                "Display name is required.");
        }

        displayName = displayName.Trim();

        if (displayName.Length > 100)
        {
            throw new ArgumentException(
                "Display name cannot exceed 100 characters.");
        }

        var setting = await _dbContext.AppSettings
            .FirstOrDefaultAsync(
                x => x.Key == DisplayNameKey,
                cancellationToken);

        if (setting is null)
        {
            setting = new AppSetting
            {
                Key = DisplayNameKey,
                Value = displayName,
                UpdatedAtUtc = DateTime.UtcNow
            };

            _dbContext.AppSettings.Add(setting);
        }
        else
        {
            setting.Value = displayName;
            setting.UpdatedAtUtc = DateTime.UtcNow;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}