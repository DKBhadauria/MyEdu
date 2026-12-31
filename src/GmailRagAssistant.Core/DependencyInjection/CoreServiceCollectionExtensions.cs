using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using GmailRagAssistant.Core.Configuration;
using GmailRagAssistant.Core.Data;
using GmailRagAssistant.Core.Email;
using GmailRagAssistant.Core.Llm;
using GmailRagAssistant.Core.Prompts;
using GmailRagAssistant.Core.WebIngestion;

namespace GmailRagAssistant.Core.DependencyInjection;

public static class CoreServiceCollectionExtensions
{
    /// <summary>
    /// Registers config options (bound from appsettings + User Secrets/env vars, never literals),
    /// the LLM provider clients + router, and the prompt template loader.
    /// </summary>
    public static IServiceCollection AddGmailRagAssistantCore(this IServiceCollection services, IConfiguration configuration, string contentRootPath)
    {
        services.Configure<GroqOptions>(configuration.GetSection(GroqOptions.SectionName));
        services.Configure<GeminiOptions>(configuration.GetSection(GeminiOptions.SectionName));
        services.Configure<OpenRouterOptions>(configuration.GetSection(OpenRouterOptions.SectionName));
        services.Configure<LlmRetryOptions>(configuration.GetSection(LlmRetryOptions.SectionName));
        services.Configure<GoogleOptions>(configuration.GetSection(GoogleOptions.SectionName));
        services.Configure<AzureStorageOptions>(configuration.GetSection(AzureStorageOptions.SectionName));
        services.Configure<AzureSearchOptions>(configuration.GetSection(AzureSearchOptions.SectionName));
        services.Configure<RagOptions>(configuration.GetSection(RagOptions.SectionName));
        services.Configure<EmailOptions>(configuration.GetSection(EmailOptions.SectionName));
        services.Configure<McpOptions>(configuration.GetSection(McpOptions.SectionName));

        services.AddHttpClient<GroqClient>();
        services.AddHttpClient<GeminiClient>();
        services.AddHttpClient<OpenRouterClient>();
        services.AddSingleton<ILlmRouter, LlmRouter>();

        var promptsDirectory = Path.GetFullPath(
            Path.Combine(contentRootPath, configuration["Prompts:Directory"] ?? "../../Prompts"));
        services.AddSingleton<IPromptTemplateLoader>(new PromptTemplateLoader(promptsDirectory));

        var dbPath = Path.Combine(contentRootPath, "app.db");
        services.AddSingleton(new SqliteConnectionFactory(dbPath));
        services.AddScoped<IEmailRepository, EmailRepository>();
        services.AddScoped<IDocumentRepository, DocumentRepository>();

        var tokenStorePath = Path.Combine(contentRootPath, ".gmail-token-store");
        services.AddScoped<IEmailService>(sp => new GmailEmailService(
            sp.GetRequiredService<IOptions<GoogleOptions>>(),
            sp.GetRequiredService<IOptions<EmailOptions>>(),
            tokenStorePath,
            sp.GetRequiredService<IEmailRepository>(),
            sp.GetRequiredService<ILogger<GmailEmailService>>()));

        services.AddScoped<IPlaywrightIngestionService, PlaywrightIngestionService>();

        return services;
    }
}
