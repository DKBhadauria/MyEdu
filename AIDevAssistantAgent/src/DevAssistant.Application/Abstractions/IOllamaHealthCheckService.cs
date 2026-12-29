using DevAssistant.Application.Models;

namespace DevAssistant.Application.Abstractions;

public interface IOllamaHealthCheckService
{
    Task<OllamaHealthResult> CheckAsync(
        CancellationToken cancellationToken = default);
}
