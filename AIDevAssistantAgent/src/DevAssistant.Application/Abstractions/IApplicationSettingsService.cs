using DevAssistant.Application.Models;

namespace DevAssistant.Application.Abstractions;

public interface IApplicationSettingsService
{
    Task<ApplicationSettingsDto> GetAsync(
        CancellationToken cancellationToken = default);

    Task UpdateAsync(
        string displayName,
        CancellationToken cancellationToken = default);
}