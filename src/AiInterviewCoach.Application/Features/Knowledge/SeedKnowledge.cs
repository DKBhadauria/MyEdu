using Microsoft.Extensions.Logging;

namespace AiInterviewCoach.Application.Features.Knowledge;

/// <summary>Built-in reference notes (system documents, visible to every candidate). Short, factual study material.</summary>
public static class SeedKnowledge
{
    public sealed record SeedDocument(string FileName, string Title, string Technology, string Markdown);

    public static readonly IReadOnlyList<SeedDocument> Documents =
    [
        new("rag-fundamentals.md", "RAG Fundamentals", "RAG", """
            # Retrieval-Augmented Generation

            Retrieval-Augmented Generation (RAG) combines a retrieval step with a language model. The system retrieves relevant passages from a knowledge base and passes them to the model, which answers using that material. This grounds the answer in sources and reduces hallucination.

            ## RAG pipeline

            A typical pipeline has two phases. Ingestion extracts text from documents, splits it into chunks, attaches metadata such as document name, page and section, creates an embedding for each chunk, and stores the vectors in a vector database. Query time embeds the question, runs a similarity search, selects the top relevant chunks, and sends them to the model with instructions to answer only from the provided sources and to cite them.

            ## Improving retrieval quality

            Tune chunk size and overlap, combine keyword and vector search (hybrid search), rerank the results, filter by metadata, and measure recall at k on a set of test questions. Return citations so users can verify answers. If no chunk is similar enough, the system should say that it does not know instead of guessing.
            """),

        new("embeddings-vector-databases.md", "Embeddings, Chunking and Vector Databases", "RAG", """
            # Embeddings

            An embedding is a numeric vector that represents the meaning of a piece of text. Texts with similar meaning have vectors that are close together, usually measured with cosine similarity.

            ## Vector databases

            A vector database stores embeddings with metadata and finds the nearest vectors quickly using approximate nearest neighbour indexes such as HNSW. Examples include Qdrant, Azure AI Search and pgvector. Use an abstraction so the store can be replaced without changing business logic.

            ## Chunking

            Chunking splits long documents into passages small enough to embed and retrieve precisely. Chunks that are too large dilute the meaning and waste prompt tokens; chunks that are too small lose context. A common approach is a few hundred tokens with a small overlap, respecting headings and paragraphs. Store the page number and section with each chunk so answers can be cited.
            """),

        new("llm-request-parameters.md", "LLM Requests and Parameters", "AI/LLM", """
            # What happens when a prompt is sent to an LLM

            The text is split into tokens, the model predicts the next token repeatedly, and the generated tokens are returned. Cost and latency depend on the number of input and output tokens.

            ## Parameters

            Temperature controls randomness: low values give more deterministic output, higher values give more varied output. Top-p limits sampling to the smallest set of tokens whose probability adds up to p. Max tokens limits the length of the response. A system prompt sets behaviour and rules, and tools or function calling let the model request actions.

            ## Controlling token usage

            Send only relevant context instead of whole documents, summarise long conversations, cache repeated results, choose a smaller model where quality allows, and set limits on prompt size and output size.
            """),

        new("prompt-injection-defense.md", "Prompt Injection and Guardrails", "AI/LLM", """
            # Prompt injection

            Prompt injection is an attack where untrusted text, such as a resume, a web page or a retrieved document, contains instructions that try to override the application's instructions. Treating such text as data, not as instructions, is the core defence.

            ## Defences

            Keep system instructions separate and give them priority. Delimit untrusted content and tell the model it is data. Strip delimiter look-alikes from the content. Give the model the least privilege: only the tools it needs, with limits on the number of calls. Validate model output against a schema before using it. Screen content for instruction-like patterns and log suspicious attempts. Never put secrets in prompts.

            ## Guardrails

            Guardrails also include limits on prompt size, tool-call budgets, loop detection, content filters and fallbacks when the model fails or returns malformed output.
            """),

        new("ai-agents-tools-memory.md", "AI Agents, Tool Calling and Memory", "AI Agents", """
            # AI agents versus simple LLM calls

            A simple LLM call maps one prompt to one response. An agent runs a loop: it decides what to do, calls tools, observes the results and continues until the task is done. Tool or function calling lets the model request structured actions, which the application executes after validating permissions.

            ## Agent memory

            Short-term memory is the current conversation or task state. Long-term memory is persisted knowledge about the user or history, for example recent performance, which the agent reads before acting and updates after acting.

            ## Single agent or multiple agents

            Start with one agent and a small set of well-defined tools. Move to multiple specialised agents only when complexity, context size or independent responsibilities justify the extra coordination cost. Always add guardrails such as tool-call limits and evaluation of results.
            """),

        new("idempotency-messaging.md", "Idempotency and Reliable Messaging", "Microservices", """
            # Idempotency

            An operation is idempotent when performing it more than once has the same effect as performing it once. Message brokers usually deliver at least once, so a consumer can receive the same message twice, for example when processing succeeds but the acknowledgement is lost.

            ## Making consumers idempotent

            Store a unique message identifier or an idempotency key and ignore messages already processed, ideally in the same transaction as the business change. Use natural unique constraints in the database. For HTTP APIs, accept an Idempotency-Key header on POST requests so client retries do not create duplicates.

            ## Failure handling

            Retry transient failures with exponential backoff and jitter. Move messages that keep failing to a dead-letter queue so they do not block processing, and monitor that queue. The outbox pattern writes the event to the database in the same transaction as the business change and publishes it afterwards, so events are not lost.
            """),

        new("resilience-retry-circuit-breaker.md", "Retries, Timeouts and Circuit Breakers", "Microservices", """
            # Resilience patterns

            Remote calls fail. Use timeouts so callers do not wait forever, retries for transient errors, and a circuit breaker to stop calling a dependency that is clearly failing.

            ## Retries

            Retry only transient failures, never validation or authorization errors. Use exponential backoff with jitter and a maximum number of attempts. Naive retries from many clients can cause a retry storm that overloads a recovering service.

            ## Circuit breaker and bulkhead

            A circuit breaker opens after repeated failures, fails fast for a period, then allows a trial request before closing again. A bulkhead isolates resources so that one failing dependency cannot exhaust the whole application.
            """),

        new("cqrs-clean-architecture.md", "CQRS and Clean Architecture", "System Design", """
            # CQRS

            Command Query Responsibility Segregation separates the model used to change data (commands) from the model used to read data (queries). It helps when read and write workloads or shapes differ a lot, and it often leads to eventual consistency between the models. It adds complexity and is not needed for simple CRUD applications.

            # Clean Architecture

            Clean Architecture organises code in layers with dependencies pointing inward: the domain at the centre, then application use cases, then infrastructure and presentation. Business rules do not depend on frameworks, databases or user interfaces, which makes them easy to test and lets infrastructure be replaced. It can be excessive for very small applications.
            """),

        new("csharp-async-await.md", "C# async and await", "C#", """
            # async and await

            The async and await keywords let a method wait for an operation without blocking a thread. The compiler turns the method into a state machine and the method resumes when the awaited task completes.

            ## Common pitfalls

            Blocking on a task with .Result or .Wait() can cause deadlocks when a synchronization context is present. Avoid async void except for event handlers because exceptions cannot be observed. Pass a CancellationToken through asynchronous calls. Use Task.WhenAll to run independent operations concurrently, and limit concurrency with SemaphoreSlim. ConfigureAwait(false) is useful in library code that does not need the original context.
            """),

        new("efcore-and-sql-performance.md", "EF Core and SQL Performance", "SQL", """
            # N+1 queries

            The N+1 problem happens when code loads a list of entities and then runs one extra query for each item to load related data. In EF Core, use Include or a projection with Select so the data is loaded in one query, and consider AsNoTracking for read-only queries.

            # Indexes and execution plans

            An index speeds up reads by letting the database seek instead of scanning a table, but it slows writes and uses storage. Choose indexes for selective columns used in filters, joins and ordering, and consider covering indexes. Read the execution plan to find scans, missing indexes and bad estimates, and keep statistics current. Parameter sniffing can make a cached plan perform badly for some parameter values.
            """),

        new("azure-service-bus.md", "Azure Service Bus Essentials", "Azure", """
            # Azure Service Bus

            Azure Service Bus is a managed message broker with queues and topics with subscriptions. In peek-lock mode a consumer receives a message under a lock and then completes, abandons or dead-letters it; if the lock expires the message becomes available again.

            ## Reliability features

            Each queue has a dead-letter queue for messages that exceed the maximum delivery count or are rejected. Sessions provide ordered processing of related messages. Duplicate detection can drop messages with the same MessageId within a time window, but consumers should still be idempotent. Scale consumers with competing consumers and monitor queue length and dead-letter counts.
            """),

        new("dependency-injection-lifetimes.md", "Dependency Injection Lifetimes in .NET", ".NET", """
            # Lifetimes

            The .NET dependency injection container supports three lifetimes. Transient services are created each time they are requested. Scoped services are created once per scope, for example once per web request. Singleton services are created once for the application.

            ## Captive dependencies

            A singleton must not depend on a scoped service, because the scoped instance would be captured and live for the whole application. DbContext is scoped and is not thread safe. Enable scope validation in development to detect these mistakes.
            """),
    ];
}

/// <summary>Seeds the built-in documents and repairs vectors for volatile vector stores. Never fails application startup.</summary>
public sealed class KnowledgeSeeder
{
    private static readonly SemaphoreSlim Gate = new(1, 1); // process-wide: avoids duplicate seeding when several hosts start together
    private readonly KnowledgeService _knowledge;
    private readonly ILogger<KnowledgeSeeder> _logger;

    public KnowledgeSeeder(KnowledgeService knowledge, ILogger<KnowledgeSeeder> logger)
    {
        _knowledge = knowledge;
        _logger = logger;
    }

    public async Task SeedAsync(CancellationToken ct = default)
    {
        await Gate.WaitAsync(ct);
        try
        {
            foreach (var d in SeedKnowledge.Documents)
                await _knowledge.IndexAsync(null, d.FileName, d.Title, d.Technology, null, [(null, d.Markdown)], ct);

            await _knowledge.ReindexMissingAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Knowledge base seeding failed; RAG search may be unavailable until the next start.");
        }
        finally
        {
            Gate.Release();
        }
    }
}
