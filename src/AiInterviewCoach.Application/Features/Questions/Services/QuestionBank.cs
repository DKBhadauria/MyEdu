using AiInterviewCoach.Domain.Questions;
using static AiInterviewCoach.Domain.Questions.QuestionCategory;
using static AiInterviewCoach.Domain.Questions.QuestionDifficulty;

namespace AiInterviewCoach.Application.Features.Questions.Services;

public interface IQuestionBank
{
    IReadOnlyList<InterviewQuestion> All { get; }
}

/// <summary>Curated, static seed question bank. Technology names are canonical (see TechnologyNormalizer).</summary>
public sealed class QuestionBank : IQuestionBank
{
    public IReadOnlyList<InterviewQuestion> All { get; } = Build();

    private static InterviewQuestion Q(string id, string tech, QuestionCategory cat, QuestionDifficulty diff, int minYears,
        string text, string[] expected, string[]? followUp = null, CodingProblem? coding = null)
        => new(id, tech, cat, diff, minYears, text, expected, followUp ?? [], QuestionSource.QuestionBank, coding);

    private static List<InterviewQuestion> Build() =>
    [
        // ---------------- C# ----------------
        Q("csharp-con-001", "C#", Conceptual, Easy, 0, "What is the difference between a class and a struct in C#?", ["value vs reference type", "stack/heap", "boxing", "immutability"]),
        Q("csharp-con-002", "C#", Conceptual, Easy, 0, "Explain the four pillars of OOP and show how C# supports each.", ["encapsulation", "inheritance", "polymorphism", "abstraction"]),
        Q("csharp-con-003", "C#", Conceptual, Medium, 1, "What is the difference between an interface and an abstract class, and when would you choose each?", ["multiple inheritance", "default interface methods", "shared state", "contracts"]),
        Q("csharp-con-004", "C#", Conceptual, Medium, 2, "How do delegates, events and Func/Action relate to each other?", ["multicast", "event encapsulation", "memory leaks from handlers"]),
        Q("csharp-pra-005", "C#", Practical, Medium, 2, "Explain deferred execution in LINQ and a bug it can cause.", ["IEnumerable vs materialize", "multiple enumeration", "closures"]),
        Q("csharp-pra-006", "C#", Practical, Senior, 4, "How does async/await work under the hood, and what is the risk of .Result or .Wait()?", ["state machine", "SynchronizationContext", "deadlock", "ConfigureAwait"], ["ValueTask", "async void"]),
        Q("csharp-con-007", "C#", Conceptual, Senior, 5, "Explain how the .NET garbage collector generations work and how IDisposable/finalizers interact with it.", ["gen0/1/2", "LOH", "dispose pattern", "SuppressFinalize"]),
        Q("csharp-sce-008", "C#", ScenarioBased, Senior, 5, "A shared in-memory cache is corrupted under load. How would you diagnose and make it thread-safe?", ["race conditions", "lock", "ConcurrentDictionary", "immutability"]),
        Q("csharp-opt-009", "C#", Optimization, Lead, 8, "Describe how you would find and fix allocation-heavy hot paths in a high-throughput .NET service.", ["profiling", "Span<T>", "ArrayPool", "struct vs class", "benchmarkdotnet"]),
        Q("csharp-arc-010", "C#", Architecture, Lead, 8, "How do you apply SOLID and common design patterns to keep a large C# codebase maintainable? Give a case where you intentionally broke a principle.", ["SRP", "DIP", "trade-offs", "over-engineering"]),
        Q("csharp-prg-011", "C#", Programming, Easy, 0, "Write a C# method that compresses a string by run-length encoding.", ["loop", "StringBuilder", "edge cases: empty string"], ["time complexity"], new("\"aaabbcaadee\"", "\"a3b2c1a2d1e2\"", "Input may be empty")),
        Q("csharp-prg-012", "C#", Programming, Easy, 0, "Write a method returning the second largest number in an int array without LINQ.", ["single pass", "duplicates", "arrays with <2 distinct"], null, new("[5, 1, 9, 9, 3]", "5", "No LINQ or sorting")),
        Q("csharp-prg-013", "C#", Programming, Easy, 0, "Find the first non-repeating character in a string.", ["dictionary counting", "order preservation", "O(n)"], null, new("\"swiss\"", "'w'")),
        Q("csharp-prg-014", "C#", Programming, Medium, 1, "Reverse a singly linked list iteratively and explain its complexity.", ["pointer manipulation", "O(n) time O(1) space", "null head"], null, new("1->2->3->null", "3->2->1->null")),
        Q("csharp-prg-015", "C#", Programming, Medium, 2, "Given an array of n-1 distinct numbers from 1..n, find the missing number.", ["sum formula", "XOR", "overflow"], null, new("[1,2,4,5]", "3")),
        Q("csharp-prg-016", "C#", Programming, Medium, 2, "Detect duplicate numbers in an array and return each duplicate once.", ["HashSet", "O(n)", "sort alternative"], null, new("[1,2,3,2,4,1]", "[2,1]")),
        Q("csharp-prg-017", "C#", Programming, Medium, 2, "Implement a sorting algorithm of your choice without built-in sorting and analyze it.", ["algorithm choice", "stability", "complexity"]),
        Q("csharp-dbg-018", "C#", Debugging, Medium, 2, "This code calls an async method in a loop and sometimes throws 'Collection was modified'. Find and explain the bug.", ["shared mutable state", "concurrency", "fix options"], null,
            new("Run ProcessAll(items)", "Explain the failure and provide a corrected version", null,
                """
public async Task ProcessAll(List<Item> items)
{
    foreach (var item in items)
    {
        _ = Task.Run(async () =>
        {
            await HandleAsync(item);
            items.Remove(item);
        });
    }
}
""")),
        Q("csharp-prg-019", "C#", Programming, Senior, 4, "Implement IDisposable correctly for a class that owns both managed and unmanaged resources.", ["dispose pattern", "finalizer", "GC.SuppressFinalize", "idempotent Dispose"]),
        Q("csharp-prg-020", "C#", Programming, Senior, 5, "Write a thread-safe, bounded-concurrency async method that downloads a list of URLs.", ["SemaphoreSlim", "Task.WhenAll", "CancellationToken", "error handling"]),
        Q("csharp-opt-021", "C#", Optimization, Senior, 4, "Optimize this LINQ query that is called inside a loop and causes repeated enumeration.", ["materialization", "lookup/dictionary", "complexity reduction"], null,
            new("orders (n) and customers (m)", "Same result with lower complexity", null,
                """
foreach (var o in orders)
{
    var c = customers.Where(x => x.Id == o.CustomerId).FirstOrDefault();
    Console.WriteLine(c?.Name);
}
""")),
        Q("csharp-prg-022", "C#", Programming, Lead, 8, "Design and implement a generic, thread-safe LRU cache.", ["dictionary + linked list", "locking strategy", "generics", "eviction"]),
        Q("csharp-prg-023", "C#", Programming, Easy, 0, "Write a method that returns the frequency of each character in a string.", ["Dictionary<char,int>", "case sensitivity", "edge cases: empty string"], ["Unicode"], new("\"hello\"", "h:1, e:1, l:2, o:1", "Input may be empty or null")),
        Q("csharp-prg-024", "C#", Programming, Easy, 0, "Write a method that checks whether a string is a palindrome, ignoring case and non-alphanumeric characters.", ["two pointers", "edge cases: empty string", "O(n)"], null, new("\"A man, a plan, a canal: Panama\"", "true")),
        Q("csharp-prg-025", "C#", Programming, Medium, 1, "Given an int array and a target, return the indices of two numbers that add up to the target.", ["Dictionary lookup", "O(n)", "edge cases: no solution", "duplicates"], null, new("[2,7,11,15], target 9", "[0,1]", "Exactly one solution may exist")),
        Q("csharp-prg-026", "C#", Programming, Medium, 2, "Write a method that checks whether a string of brackets ()[]{} is balanced.", ["Stack<char>", "O(n)", "edge cases: empty string", "unmatched closing"], null, new("\"{[()]}\"", "true")),
        Q("csharp-prg-027", "C#", Programming, Senior, 4, "Write an async method that calls a flaky operation with retry and exponential backoff, honouring cancellation.", ["CancellationToken", "exponential backoff", "jitter", "retry only transient errors", "Task.Delay"], ["idempotency"], new("Func<CancellationToken, Task<string>> op, int maxAttempts", "Result of op or the last exception after maxAttempts")),
        Q("csharp-prg-028", "C#", Programming, Senior, 5, "Design and implement a small dependency-injection friendly service: an INotifier with email and SMS implementations chosen at runtime, registered with the .NET DI container.", ["interface segregation", "DI registration", "lifetimes", "strategy/factory", "testability"]),
        Q("csharp-prg-029", "C#", Programming, Lead, 8, "Merge overlapping intervals and analyze the complexity.", ["sort by start", "O(n log n)", "edge cases: empty input", "adjacent intervals"], null, new("[[1,3],[2,6],[8,10],[15,18]]", "[[1,6],[8,10],[15,18]]")),
        Q("python-prg-004", "Python", Programming, Medium, 2, "Write a Python function that returns the first non-repeating character of a string, or None.", ["Counter", "O(n)", "edge cases: empty string"], null, new("\"swiss\"", "'w'")),

        // ---------------- .NET ----------------
        Q("dotnet-con-001", ".NET", Conceptual, Easy, 0, "What is the difference between .NET Framework and modern .NET?", ["cross-platform", "performance", "side-by-side"]),
        Q("dotnet-pra-002", ".NET", Practical, Medium, 2, "Explain dependency injection lifetimes (transient, scoped, singleton) and a captive-dependency bug.", ["lifetimes", "scope validation", "DbContext"]),
        Q("dotnet-pra-003", ".NET", Practical, Senior, 5, "How would you implement background processing in .NET reliably, including graceful shutdown?", ["BackgroundService", "channels/queues", "StopAsync", "idempotency"]),
        Q("dotnet-opt-004", ".NET", Optimization, Lead, 8, "How would you diagnose a .NET service with high CPU and growing memory in production?", ["dotnet-counters", "dump analysis", "GC metrics", "tracing"]),

        // ---------------- ASP.NET Core ----------------
        Q("aspnet-con-001", "ASP.NET Core", Conceptual, Easy, 0, "Explain the ASP.NET Core request pipeline and middleware.", ["order of middleware", "short-circuit", "Use/Run/Map"]),
        Q("aspnet-pra-002", "ASP.NET Core", Practical, Medium, 2, "How do Minimal APIs differ from controllers and when would you use route groups and endpoint filters?", ["route groups", "filters", "TypedResults", "validation"]),
        Q("aspnet-sec-003", "ASP.NET Core", Security, Senior, 4, "How would you implement authentication and authorization (policies, JWT/cookies) in an ASP.NET Core API?", ["authN vs authZ", "claims", "policies", "token expiry"]),
        Q("aspnet-opt-004", "ASP.NET Core", Optimization, Senior, 5, "What techniques improve ASP.NET Core API throughput and latency?", ["async I/O", "caching", "response compression", "pooling", "pagination"]),
        Q("aspnet-arc-005", "ASP.NET Core", Architecture, Lead, 8, "How do you structure cross-cutting concerns (logging, validation, error handling, rate limiting) across many services?", ["middleware", "ProblemDetails", "correlation IDs", "shared libraries vs duplication"]),

        // ---------------- Web API ----------------
        Q("webapi-con-001", "Web API", Conceptual, Easy, 0, "What makes an API RESTful, and what do HTTP verbs and status codes convey?", ["resources", "idempotent verbs", "status codes"]),
        Q("webapi-pra-002", "Web API", Practical, Medium, 2, "How do you version an API and avoid breaking clients?", ["URL/header versioning", "deprecation", "backward compatibility"]),
        Q("webapi-sce-003", "Web API", ScenarioBased, Senior, 5, "A POST endpoint is retried by clients and creates duplicate orders. How do you fix it?", ["idempotency keys", "unique constraints", "retry semantics"]),

        // ---------------- EF Core ----------------
        Q("efcore-con-001", "EF Core", Conceptual, Easy, 0, "What is EF Core, and what is the difference between tracking and no-tracking queries?", ["change tracker", "AsNoTracking", "performance"]),
        Q("efcore-pra-002", "EF Core", Practical, Medium, 2, "What is the N+1 problem and how do you avoid it in EF Core?", ["Include", "projection", "split queries"]),
        Q("efcore-pra-003", "EF Core", Practical, Senior, 5, "How do you handle concurrency conflicts and migrations safely in a production EF Core application?", ["row version", "optimistic concurrency", "migration bundles", "zero-downtime"]),

        // ---------------- SQL ----------------
        Q("sql-con-001", "SQL", Conceptual, Easy, 0, "Explain the different types of SQL joins with examples.", ["inner/left/right/full", "cross join", "null handling"]),
        Q("sql-pra-002", "SQL", Practical, Medium, 2, "When does an index help, and when can it hurt? Explain clustered vs non-clustered indexes.", ["selectivity", "write overhead", "covering index"]),
        Q("sql-opt-003", "SQL", Optimization, Senior, 4, "A query became slow in production. Walk through how you'd use the execution plan to tune it.", ["scans vs seeks", "statistics", "parameter sniffing", "missing indexes"]),
        Q("sql-pra-004", "SQL", Practical, Senior, 5, "Explain transaction isolation levels and how deadlocks occur and are resolved.", ["read committed", "snapshot", "lock ordering", "retry"]),
        Q("sql-prg-005", "SQL", Programming, Medium, 2, "Write a SQL query to find the second highest salary per department.", ["window functions", "DENSE_RANK", "ties"], null, new("Employees(Id, Dept, Salary)", "One row per department")),
        Q("sql-arc-006", "SQL", Architecture, Lead, 8, "How would you scale a relational database for a high-volume workload?", ["indexing", "read replicas", "partitioning", "sharding trade-offs", "caching"]),

        // ---------------- Azure ----------------
        Q("azure-cld-001", "Azure", Cloud, Easy, 0, "What are the main Azure compute options and how do you choose between them?", ["App Service", "Functions", "AKS/Container Apps", "VMs"]),
        Q("azure-cld-002", "Azure", Cloud, Medium, 2, "How do Azure Key Vault and managed identities improve application security?", ["secret rotation", "no credentials in code", "RBAC"]),
        Q("azure-cld-003", "Azure", Cloud, Senior, 4, "Design a messaging flow with Azure Service Bus: how do you handle duplicates, dead-lettering, ordering and retries?", ["peek-lock", "DLQ", "sessions", "idempotent consumers", "scaling"], ["poison messages", "monitoring"]),
        Q("azure-arc-004", "Azure", Architecture, Lead, 8, "Design a highly available, multi-region Azure deployment with a defined disaster-recovery strategy.", ["RTO/RPO", "Traffic Manager/Front Door", "geo-replication", "failover testing"]),

        // ---------------- Microservices ----------------
        Q("micro-con-001", "Microservices", Conceptual, Medium, 2, "What are the trade-offs of microservices compared with a monolith?", ["independent deployment", "distributed complexity", "data ownership"]),
        Q("micro-sce-002", "Microservices", ScenarioBased, Senior, 4, "How would you handle failure when Service A publishes an event but Service B is unavailable?", ["retry with backoff", "dead-letter queue", "idempotency", "outbox pattern"], ["ack lost after processing", "poison messages"]),
        Q("micro-arc-003", "Microservices", Architecture, Senior, 5, "How would you implement idempotency across services?", ["idempotency keys", "dedupe store", "natural keys", "at-least-once delivery"]),
        Q("micro-arc-004", "Microservices", Architecture, Lead, 8, "When would you use CQRS, and what problems does it introduce?", ["read/write models", "eventual consistency", "complexity", "event sourcing relation"]),
        Q("micro-arc-005", "Microservices", Architecture, Lead, 8, "How do you manage distributed transactions: saga vs two-phase commit?", ["saga choreography/orchestration", "compensation", "consistency trade-offs"]),
        Q("micro-sys-006", "Microservices", SystemDesign, Architect, 12, "Design a scalable microservices platform for a high-volume order-processing system.", ["service boundaries", "async messaging", "data consistency", "observability", "scaling"]),
        Q("micro-arc-007", "Microservices", Architecture, Senior, 5, "How do you apply retry, timeout and circuit-breaker patterns, and what can go wrong with naive retries?", ["exponential backoff", "jitter", "retry storms", "bulkheads"]),

        // ---------------- System Design ----------------
        Q("sysdes-sys-001", "System Design", SystemDesign, Senior, 5, "Design a scalable Web API that serves millions of requests per day.", ["load balancing", "caching", "stateless services", "database scaling", "rate limiting"]),
        Q("sysdes-sys-002", "System Design", SystemDesign, Senior, 5, "Design a URL shortener. How do you generate IDs and handle scale?", ["ID generation", "storage", "caching", "analytics"]),
        Q("sysdes-arc-003", "System Design", Architecture, Lead, 8, "Explain Clean Architecture and DDD: what problems do they solve and when are they overkill?", ["dependency rule", "bounded contexts", "aggregates", "overengineering"]),
        Q("sysdes-sys-004", "System Design", SystemDesign, Lead, 8, "Design a multi-tenant SaaS platform: isolation, data model, noisy neighbours and security.", ["tenant isolation", "per-tenant limits", "data partitioning", "authorization"]),
        Q("sysdes-sys-005", "System Design", SystemDesign, Architect, 12, "How do you design for observability, high availability and disaster recovery across a large platform?", ["SLOs", "tracing/metrics/logs", "redundancy", "RTO/RPO"]),
        Q("sysdes-arc-006", "System Design", Architecture, Lead, 8, "Design an API gateway strategy including authentication, throttling and caching.", ["edge auth", "rate limits", "BFF", "caching"]),

        // ---------------- Blazor ----------------
        Q("blazor-con-001", "Blazor", Conceptual, Easy, 0, "What are the Blazor hosting models (Server, WebAssembly, Web App) and their trade-offs?", ["SignalR circuit", "download size", "latency", "render modes"]),
        Q("blazor-pra-002", "Blazor", Practical, Medium, 2, "How do component lifecycle methods and state management work in Blazor?", ["OnInitializedAsync", "StateHasChanged", "cascading values", "parameters"]),
        Q("blazor-opt-003", "Blazor", Optimization, Senior, 4, "How would you diagnose and fix performance problems and memory leaks in a Blazor app?", ["virtualization", "dispose handlers", "render batching", "circuit state"]),

        // ---------------- AI / LLM ----------------
        Q("ai-con-001", "AI/LLM", AiLlm, Easy, 0, "What is Generative AI, and what is an LLM?", ["tokens", "transformers", "pretraining", "limitations"]),
        Q("ai-con-002", "AI/LLM", AiLlm, Medium, 1, "What parameters influence an LLM request (temperature, top-p, max tokens) and how do they change output?", ["determinism", "sampling", "cost/latency"]),
        Q("ai-pra-003", "AI/LLM", AiLlm, Senior, 3, "How do you control token usage and cost in an LLM-powered application?", ["context trimming", "caching", "smaller models", "limits"]),
        Q("ai-sec-004", "AI/LLM", Security, Senior, 3, "How do you defend an LLM application against prompt injection?", ["treat input as data", "tool permissions", "output validation", "least privilege"]),
        Q("ai-arc-005", "AI/LLM", Architecture, Lead, 6, "How would you deploy and monitor an AI-powered application in production?", ["evaluation", "tracing", "fallbacks", "cost dashboards", "versioned prompts"]),

        // ---------------- RAG ----------------
        Q("rag-con-001", "RAG", Rag, Easy, 0, "What is RAG, and what is an embedding?", ["retrieval + generation", "vector similarity", "grounding"]),
        Q("rag-con-002", "RAG", Rag, Medium, 1, "Why use a vector database, and what is chunking?", ["semantic search", "chunk size/overlap", "metadata"]),
        Q("rag-pra-003", "RAG", Rag, Senior, 3, "How do you evaluate and improve retrieval quality in a RAG system?", ["recall@k", "reranking", "hybrid search", "chunking strategy", "citations"]),
        Q("rag-sys-004", "RAG", SystemDesign, Lead, 6, "How would you build a production RAG system?", ["ingestion pipeline", "vector store abstraction", "freshness", "access control", "evaluation"]),

        // ---------------- AI Agents ----------------
        Q("agent-con-001", "AI Agents", AgenticAi, Medium, 1, "How do AI agents differ from simple LLM calls, and what is tool/function calling?", ["loop with tools", "planning", "state", "guardrails"]),
        Q("agent-pra-002", "AI Agents", AgenticAi, Senior, 3, "What is agent memory and what guardrails would you add to prevent runaway tool use?", ["short/long-term memory", "tool-call limits", "loop detection", "permissions"]),
        Q("agent-arc-003", "AI Agents", AgenticAi, Lead, 6, "When would you move from a single agent to a multi-agent architecture?", ["complexity", "specialization", "coordination cost", "evaluation"]),

        // ---------------- Design Patterns ----------------
        Q("pattern-con-001", "Design Patterns", Conceptual, Medium, 1, "Explain the Factory, Strategy and Decorator patterns with a practical example each.", ["intent", "when to use", "alternatives"]),
        Q("pattern-arc-002", "Design Patterns", Architecture, Senior, 5, "How do the Mediator and Repository patterns help (or hurt) in application design?", ["decoupling", "over-abstraction", "testing"]),

        // ---------------- Java ----------------
        Q("java-con-001", "Java", Conceptual, Easy, 0, "Explain the difference between JDK, JRE and JVM, and how garbage collection works at a high level.", ["bytecode", "heap/generations", "GC types"]),
        Q("java-pra-002", "Java", Practical, Medium, 2, "How do HashMap and ConcurrentHashMap work, and when is each appropriate?", ["hashing", "collisions", "thread safety"]),
        Q("java-prg-003", "Java", Programming, Easy, 0, "Write a Java method to find the first non-repeating character in a string.", ["LinkedHashMap", "O(n)", "edge cases"]),
        Q("java-pra-004", "Java", Practical, Senior, 5, "Explain the Java memory model, volatile and synchronized, and common concurrency pitfalls.", ["happens-before", "visibility", "deadlock", "executors"]),
        Q("java-arc-005", "Java", Architecture, Lead, 8, "How would you structure a large Spring-based service for testability and scalability?", ["layering", "DI", "configuration", "boundaries"]),

        // ---------------- Spring ----------------
        Q("spring-con-001", "Spring", Conceptual, Medium, 2, "How does Spring dependency injection and the bean lifecycle work?", ["IoC container", "scopes", "proxies", "@Transactional pitfalls"]),

        // ---------------- Python ----------------
        Q("python-con-001", "Python", Conceptual, Easy, 0, "Explain mutable vs immutable types and the pitfalls of mutable default arguments in Python.", ["lists/dicts", "default args", "copy semantics"]),
        Q("python-pra-002", "Python", Practical, Medium, 2, "What is the GIL, and how do you choose between threading, multiprocessing and asyncio?", ["GIL", "I/O vs CPU bound", "asyncio"]),
        Q("python-prg-003", "Python", Programming, Easy, 0, "Write a Python function that returns character frequencies for a string.", ["dict/Counter", "case handling", "complexity"]),
        Q("python-pra-004", "Python", Practical, Senior, 5, "How do generators, decorators and context managers work, and how would you use them in production code?", ["lazy evaluation", "functools.wraps", "__enter__/__exit__"]),
        Q("python-arc-005", "Python", Architecture, Lead, 8, "How would you design and deploy a scalable Python API service (FastAPI/Django)?", ["async workers", "ASGI", "caching", "task queues"]),

        // ---------------- JavaScript / React ----------------
        Q("js-con-001", "JavaScript", Conceptual, Easy, 0, "Explain closures, hoisting and the event loop in JavaScript.", ["scope", "call stack", "microtasks"]),
        Q("js-pra-002", "JavaScript", Practical, Medium, 2, "How do Promises and async/await differ, and how do you handle errors?", ["chaining", "try/catch", "Promise.all"]),
        Q("react-con-001", "React", Conceptual, Medium, 1, "How do hooks like useState and useEffect work, and what are common pitfalls?", ["dependency arrays", "stale closures", "rerenders"]),

        // ---------------- Docker / Kubernetes ----------------
        Q("docker-con-001", "Docker", Conceptual, Easy, 0, "What is the difference between an image and a container, and what makes a good Dockerfile?", ["layers", "multi-stage builds", "non-root"]),
        Q("k8s-con-001", "Kubernetes", Conceptual, Medium, 2, "Explain pods, deployments and services in Kubernetes.", ["scheduling", "rolling updates", "service discovery"]),
        Q("k8s-arc-002", "Kubernetes", Architecture, Senior, 5, "How do you design for autoscaling, resilience and zero-downtime deployments on Kubernetes?", ["HPA", "probes", "PodDisruptionBudgets", "rollouts"]),
    ];
}
