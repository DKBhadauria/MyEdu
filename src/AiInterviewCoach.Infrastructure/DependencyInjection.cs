using AiInterviewCoach.Application.Common.Interfaces;
using AiInterviewCoach.Application.Features.Interviews;
using AiInterviewCoach.Infrastructure.Documents;
using AiInterviewCoach.Infrastructure.Llm;
using AiInterviewCoach.Infrastructure.Persistence;
using AiInterviewCoach.Infrastructure.Services;
using AiInterviewCoach.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace AiInterviewCoach.Infrastructure;

/// <summary>
/// Registers Infrastructure layer services into the DI container.
/// Configures dual SQLite databases, file storage, document parsers, and LLM providers.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructureServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var appDbConn = configuration.GetConnectionString("DefaultConnection") 
            ?? "Data Source=aiinterviewcoach.db";
        var memoryDbConn = configuration.GetConnectionString("MemoryConnection") 
            ?? "Data Source=candidate_memory.db";

        services.AddDbContext<AppDbContext>(options =>
            options.UseSqlite(appDbConn));

        services.AddScoped<IAppDbContext>(provider => 
            provider.GetRequiredService<AppDbContext>());

        services.AddScoped<ICandidateMemoryStore, SqliteCandidateMemoryStore>();
        services.AddDbContext<CandidateMemoryDbContext>(options =>
            options.UseSqlite(memoryDbConn));

        // ─── File Storage & Document Parser Services ──────────────────────────
        services.AddSingleton<IResumeStorageService, LocalResumeStorageService>();
        services.AddSingleton<IDocumentParserService, DocumentParserService>();

        // ─── LLM Providers & Fallback Loop ───────────────────────────────────
        services.AddHttpClient<GeminiChatModelService>();
        services.AddHttpClient<GroqChatModelService>();
        services.AddHttpClient<MistralChatModelService>();

        services.AddSingleton<MockChatModelService>();

        services.AddScoped<IChatModelService>(provider =>
        {
            var config = provider.GetRequiredService<IConfiguration>();
            var useMock = config.GetValue<bool>("Llm:UseMock");

            var geminiKey = config["Llm:Gemini:ApiKey"];
            var groqKey = config["Llm:Groq:ApiKey"];
            var mistralKey = config["Llm:Mistral:ApiKey"];

            // If explicitly configured for mock or if no API keys are provided in development:
            if (useMock || (string.IsNullOrWhiteSpace(geminiKey) && string.IsNullOrWhiteSpace(groqKey) && string.IsNullOrWhiteSpace(mistralKey)))
            {
                return provider.GetRequiredService<MockChatModelService>();
            }

            var logger = provider.GetRequiredService<ILogger<FallbackChatModelService>>();
            var providers = new List<IChatModelService>
            {
                provider.GetRequiredService<GeminiChatModelService>(),
                provider.GetRequiredService<GroqChatModelService>(),
                provider.GetRequiredService<MistralChatModelService>()
            };

            return new FallbackChatModelService(providers, logger);
        });

        // ─── Resume Analysis Service ──────────────────────────────────────────
        services.AddScoped<IResumeAnalysisService, ResumeAnalysisService>();

        // ─── Job Description Analysis Service ─────────────────────────────────
        services.AddScoped<IJobDescriptionAnalysisService, JobDescriptionAnalysisService>();

        // ─── Answer Evaluation (Phase 8) ──────────────────────────────────────
        services.AddScoped<IAnswerEvaluationService, AnswerEvaluationService>();
        services.AddScoped<AiInterviewCoach.Application.Features.Interviews.Programming.IProgrammingEvaluationService, ProgrammingEvaluationService>();

        // ─── RAG: embeddings + vector store (Phase 12) ────────────────────────
        services.Configure<AiInterviewCoach.Application.Features.Knowledge.RagOptions>(configuration.GetSection("Rag"));
        services.AddMemoryCache(o => o.SizeLimit = 5000);

        services.AddHttpClient("ollama-embed", c =>
        {
            c.BaseAddress = new Uri((configuration["Rag:Embedding:Ollama:Url"] ?? "http://localhost:11434").TrimEnd('/') + "/");
            c.Timeout = TimeSpan.FromSeconds(60);
        });
        services.AddScoped<IEmbeddingService>(sp =>
        {
            var provider = configuration["Rag:Embedding:Provider"] ?? "Local";
            IEmbeddingService inner = provider.Equals("Ollama", StringComparison.OrdinalIgnoreCase)
                ? new AiInterviewCoach.Infrastructure.Rag.OllamaEmbeddingService(
                    sp.GetRequiredService<IHttpClientFactory>().CreateClient("ollama-embed"),
                    configuration["Rag:Embedding:Ollama:Model"] ?? "nomic-embed-text")
                : new AiInterviewCoach.Infrastructure.Rag.LocalHashEmbeddingService();
            return new AiInterviewCoach.Infrastructure.Rag.CachingEmbeddingService(inner, sp.GetRequiredService<Microsoft.Extensions.Caching.Memory.IMemoryCache>());
        });

        var qdrant = new AiInterviewCoach.Infrastructure.Rag.QdrantOptions();
        configuration.GetSection("Rag:Qdrant").Bind(qdrant);
        if ((configuration["Rag:VectorStore"] ?? "InMemory").Equals("Qdrant", StringComparison.OrdinalIgnoreCase))
        {
            services.AddHttpClient("qdrant", c =>
            {
                c.BaseAddress = new Uri(qdrant.Url.TrimEnd('/') + "/");
                c.Timeout = TimeSpan.FromSeconds(30);
                if (!string.IsNullOrWhiteSpace(qdrant.ApiKey)) c.DefaultRequestHeaders.Add("api-key", qdrant.ApiKey);
            });
            services.AddScoped<IVectorStore>(sp => new AiInterviewCoach.Infrastructure.Rag.QdrantVectorStore(
                sp.GetRequiredService<IHttpClientFactory>().CreateClient("qdrant"), qdrant));
        }
        else
        {
            services.AddSingleton<IVectorStore, AiInterviewCoach.Infrastructure.Rag.InMemoryVectorStore>();
        }

        return services;
    }
}
