using Microsoft.Extensions.DependencyInjection;
using GmailRagAssistant.Agents.Rag;

namespace GmailRagAssistant.Agents.DependencyInjection;

public static class AgentsServiceCollectionExtensions
{
    public static IServiceCollection AddGmailRagAssistantAgents(this IServiceCollection services)
    {
        services.AddScoped<IEmailTriageAgent, EmailTriageAgent>();
        services.AddScoped<IEmailReplyDraftAgent, EmailReplyDraftAgent>();
        services.AddScoped<IEmailQaAgent, EmailQaAgent>();

        services.AddSingleton<IMcpRagClient, McpRagClient>();
        services.AddScoped<IRagIngestionAgent, RagIngestionAgent>();
        services.AddScoped<IRagQaAgent, RagQaAgent>();

        return services;
    }
}
