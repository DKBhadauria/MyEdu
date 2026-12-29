namespace AiInterviewCoach.Application.Features.Questions.Services;

/// <summary>Maps free-text skill names (resume / JD) onto the canonical technology names used by the question bank.</summary>
public static class TechnologyNormalizer
{
    // (exact matches, substring matches, canonical name). Order matters: first match wins.
    private static readonly (string[] Exact, string[] Contains, string Canonical)[] Rules =
    [
        (["c#", "csharp", "c sharp"], [], "C#"),
        ([], ["asp.net", "aspnet"], "ASP.NET Core"),
        ([], ["web api", "webapi", "rest api", "restful"], "Web API"),
        ([], ["entity framework", "ef core", "efcore"], "EF Core"),
        ([], ["blazor"], "Blazor"),
        ([".net", "dotnet", "net core", ".net core", ".net framework"], [".net 5", ".net 6", ".net 7", ".net 8", ".net 9", ".net 10"], ".NET"),
        ([], ["microservice", "service bus", "rabbitmq", "kafka", "event-driven", "event driven", "cqrs", "message queue", "messaging"], "Microservices"),
        (["aws", "gcp"], ["azure", "cloud"], "Azure"),
        ([], ["sql", "postgres", "oracle", "database", "t-sql", "dapper"], "SQL"),
        (["rag"], ["retrieval augmented", "vector", "embedding"], "RAG"),
        ([], ["agent", "agentic", "langchain", "semantic kernel", "autogen"], "AI Agents"),
        (["ai", "ml", "genai", "gen ai", "llm"], ["openai", "generative ai", "machine learning", "llm", "gpt", "prompt engineering"], "AI/LLM"),
        ([], ["system design", "architecture", "clean architecture", "ddd", "domain-driven", "domain driven"], "System Design"),
        ([], ["design pattern", "solid"], "Design Patterns"),
        (["java"], ["spring boot", "j2ee", "jvm"], "Java"),
        ([], ["spring"], "Spring"),
        (["python"], ["django", "flask", "fastapi"], "Python"),
        (["javascript", "js", "typescript", "ts", "node", "node.js", "nodejs"], [], "JavaScript"),
        (["react", "react.js", "reactjs"], [], "React"),
        ([], ["docker", "container"], "Docker"),
        (["aks", "k8s"], ["kubernetes"], "Kubernetes"),
    ];

    /// <summary>Returns the canonical technology for a skill name, or null when it is not covered by the question bank.</summary>
    public static string? Normalize(string? skill)
    {
        if (string.IsNullOrWhiteSpace(skill)) return null;
        var s = skill.Trim().ToLowerInvariant();

        foreach (var (exact, contains, canonical) in Rules)
        {
            if (exact.Contains(s) || contains.Any(c => s.Contains(c)))
                return canonical;
        }
        return null;
    }
}
