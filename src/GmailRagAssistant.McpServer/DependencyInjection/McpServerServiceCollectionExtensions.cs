using Microsoft.Extensions.DependencyInjection;
using GmailRagAssistant.McpServer.Azure;

namespace GmailRagAssistant.McpServer.DependencyInjection;

public static class McpServerServiceCollectionExtensions
{
    public static IServiceCollection AddGmailRagAssistantMcpServer(this IServiceCollection services)
    {
        services.AddScoped<IAzureRagService, AzureRagService>();
        return services;
    }
}
