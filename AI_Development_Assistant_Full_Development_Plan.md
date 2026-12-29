# Personal AI Development Assistant — Full Development Plan

**Document type:** Architecture and implementation plan (planning only; no application code)  
**Prepared for:** Personal, single-developer use  
**Last reviewed:** 13 November 2026  
**Primary goal:** Build a local-first C# AI assistant that understands a .NET repository, reviews code, generates and validates unit tests, and performs controlled Git operations.

---

## 1. Project vision

Build a personal AI Development Assistant that runs on the developer's Windows machine and uses a locally hosted coding model through Ollama. It should help with four connected activities:

1. **Understand a repository** — discover the solution, projects, source files, dependencies, conventions and tests.
2. **Review code** — inspect changed code, combine deterministic analysis with AI reasoning, and report actionable findings.
3. **Generate and validate unit tests** — propose test scenarios, generate tests that fit the repository's conventions, build the solution and run tests.
4. **Automate Git safely** — create a feature branch, apply approved changes in an isolated worktree, show the diff, and commit/push/open a pull request only after explicit approval.

The tool is intended for one developer on one local computer. The first release should not require Azure, paid model APIs, cloud hosting, microservices, a vector database or a GPU.

### Product principles

- **Local-first and low-cost:** Qwen2.5-Coder 7B through the installed local Ollama server is the only model provider in the MVP.
- **C# end-to-end:** application backend, orchestration, repository analysis and execution control are implemented in C#.
- **Deterministic control around AI:** the model suggests; the application validates and executes.
- **Human approval for side effects:** no unapproved file modification, commit, push, merge or destructive command.
- **Incremental delivery:** build and verify one milestone at a time.
- **No unnecessary infrastructure:** use SQLite, local Git and standard .NET tooling first.

---

## 2. Confirmed development environment

The plan is tailored to the following environment supplied by the developer.

| Item | Current setup | Planning implication |
|---|---|---|
| Operating system | Windows (Windows 11 assumed; confirm during setup) | Use Windows-compatible .NET, Git and Ollama tooling. |
| IDE | Visual Studio 2026 | Target .NET 10 and C# 14. |
| Editor | Visual Studio Code | Optional secondary editor; use C# Dev Kit if desired. |
| Processor | Intel Core Ultra 5 235U | Local inference will be CPU-heavy unless compatible Intel GPU acceleration is detected. |
| RAM | 32 GB DDR5, 5600 MT/s | Suitable for experimenting with a quantized 7B model; leave headroom for IDE, browser and build tools. |
| Graphics | Intel integrated graphics; Windows reports 128 MB graphics memory | Do not assume meaningful GPU offload. Check actual Ollama processor allocation after driver/runtime changes. |
| Storage | 477 GB total; approximately 204 GB free at time of screenshot | Enough to start; monitor model, NuGet, build and repository storage. |
| AI runtime | Ollama installed and running locally | Use its local API; no cloud API key needed. |
| AI model | `qwen2.5-coder:7b` installed | Fixed MVP model; benchmark before considering another model. |
| Current model runtime observation | `ollama ps` showed 5.1 GB, `100% CPU`, context 4096 | Model was placed entirely on CPU with a 4096-token runtime context. This is processor placement, not a statement that total CPU utilization is 100%. |
| Database preference | SQLite | Use a local SQLite file, with EF Core if ORM is useful. |

### Hardware-specific operating rules

- Keep Qwen2.5-Coder 7B as the only required model in the MVP.
- Start with the observed 4096-token context. Do not increase context simply because a larger value is available; benchmark memory usage and latency first.
- Do not send an entire repository or very large files to the model. Use Git diffs, Roslyn symbols and narrowly selected source excerpts.
- Run one model task at a time initially. Queue long-running work rather than running several model calls concurrently.
- Keep prompts and outputs compact. Persist intermediate workflow state in SQLite rather than carrying the complete history into every model request.
- Treat Intel GPU acceleration as an optional experiment, not a prerequisite. The first release must work on CPU.

---

## 3. Technology decisions

### 3.1 Required stack

| Area | Selected technology | Why it is selected | MVP status |
|---|---|---|---|
| Language | C# | Developer's primary language | Required |
| Platform | .NET 10 LTS / C# 14 | Supported LTS release and compatible with Visual Studio 2026 | Required |
| IDE | Visual Studio 2026 | Main development environment | Required |
| Secondary editor | Visual Studio Code | Optional editing and Markdown support | Optional |
| Web UI | Blazor Web App, Interactive Server | Simple local dashboard without a separate JavaScript frontend | Required |
| Backend | ASP.NET Core Minimal APIs | Lightweight local API surface | Required |
| Architecture | Modular monolith | One local application, clear module boundaries, no distributed deployment overhead | Required |
| AI runtime | Ollama local server | Local inference, no per-token API charge | Required |
| AI model | Qwen2.5-Coder 7B | Already installed and selected | Required |
| .NET AI abstraction | Microsoft.Extensions.AI (`IChatClient`) | Keeps model interaction behind an abstraction | Recommended |
| Ollama connector | OllamaSharp | Native .NET integration path for Ollama | Recommended; verify compatible package versions at implementation time |
| Agent orchestration | Application-owned C# workflow/state machine | Predictable steps and approvals; avoids depending on model tool-calling | Required |
| Optional agent framework | Microsoft Agent Framework | Evaluate later for additional workflow/agent features; current Ollama .NET guidance uses preview package instructions | Deferred |
| C# code analysis | Roslyn / Microsoft.CodeAnalysis | Syntax trees, symbols, diagnostics and project-aware source analysis | Required |
| Build and tests | `dotnet` CLI / MSBuild | Uses the repository's real .NET build and test pipeline | Required |
| Unit testing | xUnit for this product; preserve a target repository's existing framework | Test the assistant itself and generate tests in target repositories | Required |
| Mocking | Moq (where suitable) | Familiar mock framework for generated tests and assistant tests | Recommended |
| Coverage | Coverlet | Optional coverage reporting | Later in test-generation milestone |
| Database | SQLite | Free, embedded, no database server required | Required |
| Data access | EF Core SQLite provider | Migrations and typed persistence | Recommended |
| Git | Git for Windows CLI | Local branch, diff, worktree, commit and push operations | Required |
| Git hosting integration | GitHub CLI (`gh`) or configured Git remote | Optional PR creation after local Git workflow works | Later in Git milestone |
| Logging | `ILogger` with structured logging | Built-in .NET logging; no paid service required | Required |
| Background work | .NET `BackgroundService` and an in-process job queue | Runs scans/reviews/tests without blocking the UI | Required when long-running workflows are introduced |
| UI progress | SignalR through Blazor Interactive Server | Shows status and streaming progress locally | Recommended |
| Configuration | `appsettings.json` + environment/user secrets as needed | Local settings without hardcoded secrets | Required |

### 3.2 Framework version decision

Use **.NET 10 LTS**, not .NET 11, for the initial project. .NET 11 has just entered its Standard Term Support cycle, while .NET 10 is the LTS choice. Visual Studio 2026 supports .NET 10 and C# 14. Confirm the installed SDK during setup and use the latest .NET 10 servicing patch available on the development machine.

### 3.3 AI integration decision

Use the Ollama local endpoint on the developer's machine. Keep all model calls behind one application service, such as an `IModelClient`/`IChatClient` adapter.

Recommended integration direction:

- Prefer the native Ollama .NET connector through OllamaSharp and the Microsoft.Extensions.AI abstraction where the package versions are compatible.
- The local Ollama service is expected at `http://localhost:11434` unless the developer changes it.
- Use the local native Ollama API or the supported client connector as the primary integration.
- Ollama's OpenAI-compatible endpoint can be considered as an adapter option, but Ollama documents that compatibility as experimental. Do not make the application's internal design depend on undocumented or unsupported endpoint behaviour.
- Keep model name and endpoint in local configuration, not embedded in business logic.

**Important model limitation:** Qwen2.5-Coder 7B is a relatively small local model. Do not rely on it to autonomously decide which arbitrary tools to invoke. The application should own all workflows and expose only narrow, validated operations. Ask the model for bounded analysis or structured suggestions; validate every response before use.

### 3.4 What is deliberately excluded from the MVP

- Azure OpenAI, OpenAI API or other paid model APIs.
- Cloud hosting or a hosted database.
- Microservices and Kubernetes.
- Qdrant, Azure AI Search, Pinecone or another vector database.
- Autonomous multi-agent collaboration.
- Automatic merge to main/master.
- Unrestricted terminal or PowerShell access for the model.
- A Visual Studio extension or VS Code extension.
- Multi-user login and remote access.

These can be evaluated only when the core local workflows are reliable.

---

## 4. High-level architecture

### 4.1 Component architecture diagram

```mermaid
flowchart TB
    DEV[Developer]
    UI[Blazor Web App\nLocal dashboard]
    API[ASP.NET Core Minimal APIs]
    APP[Application layer\nUse cases + workflow coordinator]
    DB[(SQLite\nTasks, findings, approvals, history)]
    AI[AI adapter\nMicrosoft.Extensions.AI + OllamaSharp]
    OLLAMA[Ollama local server\nQwen2.5-Coder 7B]
    ROSLYN[Roslyn repository analyzer]
    GIT[Git service\nAllowlisted operations]
    EXEC[Execution service\n.NET CLI build/test runner]
    FS[Local repository + isolated worktree]
    LOG[Structured logs + execution audit]

    DEV --> UI
    UI <--> API
    API --> APP
    APP <--> DB
    APP --> AI
    AI <--> OLLAMA
    APP --> ROSLYN
    APP --> GIT
    APP --> EXEC
    ROSLYN <--> FS
    GIT <--> FS
    EXEC <--> FS
    APP --> LOG
    API --> LOG
```

### 4.2 Runtime deployment diagram

```mermaid
flowchart LR
    subgraph PC[Developer Windows computer]
        BROWSER[Browser]
        subgraph APPHOST[Local DevAssistant process]
            BLAZOR[Blazor UI]
            MINAPI[Minimal API]
            WORKFLOW[Workflow coordinator]
            MODULES[AI / Roslyn / Git / Execution modules]
            SQLITE[(devassistant.db)]
        end
        OLLAMA[Ollama service\nlocalhost:11434]
        REPO[Developer's local Git repository]
        WORKTREE[Temporary AI worktree]
    end
    BROWSER <--> BLAZOR
    BLAZOR <--> MINAPI
    MINAPI --> WORKFLOW
    WORKFLOW <--> MODULES
    WORKFLOW <--> SQLITE
    MODULES <--> OLLAMA
    MODULES <--> REPO
    MODULES <--> WORKTREE
```

### 4.3 Architectural rule

The model is not the orchestrator of record. The C# application is the orchestrator of record.

- The model may propose findings, test scenarios, test code or a suggested patch.
- The application verifies paths, schemas, current Git state, command allowlists, test outcomes and approval state.
- Only the application may invoke file-writing, process execution, commit, push or pull-request operations.
- A model response must never create or expand its own permissions.

---

## 5. Solution structure

Use one solution and a modular monolith. Keep the number of deployable applications to one for the MVP.

```text
DevAssistant.sln
│
├── src/
│   ├── DevAssistant.Web/
│   │   ├── Blazor Web App
│   │   ├── ASP.NET Core Minimal APIs
│   │   ├── local dashboard and UI components
│   │   └── background job hosting
│   │
│   ├── DevAssistant.Application/
│   │   ├── use cases
│   │   ├── workflow coordinator
│   │   ├── request/response contracts
│   │   └── interfaces and policies
│   │
│   ├── DevAssistant.Domain/
│   │   ├── core entities
│   │   ├── enums and state transitions
│   │   └── business rules
│   │
│   ├── DevAssistant.Infrastructure/
│   │   ├── SQLite and EF Core
│   │   ├── filesystem access
│   │   ├── process execution
│   │   └── configuration and logging adapters
│   │
│   ├── DevAssistant.AI/
│   │   ├── Ollama client adapter
│   │   ├── prompt templates and versions
│   │   ├── structured response validation
│   │   └── model health and performance tracking
│   │
│   ├── DevAssistant.CodeAnalysis/
│   │   ├── solution and project discovery
│   │   ├── Roslyn syntax/symbol analysis
│   │   ├── changed-code context builder
│   │   └── static diagnostic adapters
│   │
│   └── DevAssistant.Git/
│       ├── repository status and diff
│       ├── worktree and branch operations
│       ├── safe commit/push operations
│       └── optional Git hosting adapter
│
├── tests/
│   ├── DevAssistant.UnitTests/
│   ├── DevAssistant.IntegrationTests/
│   └── DevAssistant.EvaluationTests/
│
├── docs/
│   ├── architecture/
│   ├── prompts/
│   └── evaluation-cases/
│
└── data/                     (local runtime data; exclude from Git)
    ├── devassistant.db
    ├── logs/
    └── artifacts/
```

The structure is a logical boundary, not a requirement to create every project on the first day. Establish the host and core boundaries first; add a module project when its responsibilities justify it. Do not split modules into independently deployed microservices.

---

## 6. Functional components and responsibilities

### 6.1 Developer dashboard (Blazor)

Purpose: provide one screen to select a repository, start tasks, inspect results and approve changes.

Planned pages:

1. **Dashboard** — Ollama status, selected repository, recent runs, build/test status and outstanding approvals.
2. **Repositories** — add/remove local repository paths, validate Git status, scan repository and view repository summary.
3. **Repository Explorer** — solution/project structure, discovered classes/interfaces, project dependencies and test projects.
4. **Code Review** — select base/current branch or commit, start review, filter findings by severity/category, accept/reject/mark false positive.
5. **Unit Test Generator** — select project/class/method, view proposed scenarios, generate tests, inspect generated files and results.
6. **Execution Details** — build/test logs, command results, duration, cancellation and retry history.
7. **Git Changes** — branch, changed files and unified diff; approve/reject commit and push operations.
8. **History and Settings** — past runs, model configuration, exclusions, limits and retention.

UI requirements:

- Show task progress and current stage.
- Allow cancellation of long-running tasks.
- Display model offline, busy, timeout and error states clearly.
- Never hide test failures or warnings behind a generic success status.
- Do not show a Push/Commit control as approved until the user explicitly confirms it.

### 6.2 Local repository manager

Responsibilities:

- Register a local repository path.
- Validate that the path exists and is a Git working tree when Git features are requested.
- Discover solution files, project files and repository-level configuration.
- Respect `.gitignore` and application exclusion rules.
- Persist repository identity and last scan time.
- Detect repository path changes or deleted folders.

Default exclusions:

- `.git`, `.vs`, `bin`, `obj`, `node_modules`, `packages`, `TestResults`, generated output, temporary folders and large binary assets.
- User-specific files and secret-bearing configuration files.
- Any user-configured exclusions.

Never index or send private keys, certificates, tokens, passwords, connection strings or `.env` contents to the model. Exclusion rules must be enforced before context reaches the AI adapter.

### 6.3 Repository intelligence and context builder

Use Roslyn and project metadata rather than blindly splitting the repository into text chunks.

Responsibilities:

- Read `.sln`/`.slnx`, `.csproj`, `global.json`, `Directory.Build.props`, `Directory.Build.targets`, `.editorconfig` and relevant README files.
- Resolve project references and package references where possible.
- Use Roslyn syntax trees and semantic symbols to identify namespaces, types, methods, properties, interfaces and references.
- Identify public API surfaces and dependency-injection registrations when available.
- Find related tests by symbol/name/reference conventions.
- Build a compact context package for a selected class/method or changed file.
- Record file hashes or timestamps so unchanged files do not need to be reprocessed unnecessarily.

Do not add a vector database in this stage. First use Roslyn, project relationships, exact symbol lookup, Git diff and optionally SQLite full-text search. Consider local embeddings only if measured search quality is insufficient.

### 6.4 AI model adapter

Responsibilities:

- Connect only to the configured local Ollama endpoint by default.
- Verify that Ollama is reachable and the configured model is installed.
- Send bounded prompts and receive model responses.
- Support cancellation and request timeouts.
- Capture request duration, prompt size, response size and error category; avoid storing full source prompts by default.
- Validate structured responses against application-owned schemas.
- Store prompt template name/version with every AI run for reproducibility.
- Prevent model output from invoking arbitrary functions or executing commands.

Model output rules:

- Treat all output as untrusted input.
- Parse structured responses strictly; reject malformed or out-of-schema output.
- Validate file paths, line ranges, enum values and output length.
- Ask for evidence from supplied source context; do not accept invented file references.
- Use small, task-specific prompts. Summarize earlier analysis rather than replaying large conversation histories.

### 6.5 Workflow coordinator

The coordinator manages a finite, persisted state machine for each task.

Example states:

- Created
- Queued
- PreparingContext
- Analyzing
- Generating
- Validating
- AwaitingApproval
- ApplyingChanges
- Building
- Testing
- ReadyToCommit
- Committing
- ReadyToPush
- Pushing
- Completed
- Failed
- Cancelled
- Rejected

State transitions must be validated by the application. For example, a task cannot enter `Pushing` unless the user-approved push request is recorded and the branch is allowed.

### 6.6 Code-review module

Inputs:

- Repository and selected base/current branch or commit.
- Git diff and changed file list.
- Roslyn-derived syntax/symbol context.
- Relevant tests and repository conventions.
- Static analyzer diagnostics.

Review dimensions:

- Functional correctness and likely defects.
- Null handling and input validation.
- Exception handling and error propagation.
- Async/await correctness, cancellation and possible deadlocks.
- Concurrency and shared-state risks when visible from the supplied context.
- Security issues such as injection, insecure deserialization, secrets and authorization omissions.
- Performance issues such as repeated I/O, inefficient loops or avoidable allocations.
- Maintainability, duplication, complexity and repository conventions.
- Missing or weak tests.

Finding contract (conceptual fields):

- Finding ID.
- Relative file path and line range.
- Title and detailed explanation.
- Category and severity (Critical, High, Medium, Low, Informational).
- Confidence (for example High/Medium/Low).
- Evidence excerpt or symbol reference from supplied context.
- Why it matters and recommended correction.
- Whether the item is a defect or an optional improvement.
- User disposition: Open, Accepted, Rejected, FalsePositive, Fixed.

Rules:

- Review changed code first; include neighboring code only when needed to understand behaviour.
- Combine Roslyn/.NET analyzer findings with AI reasoning. Do not ask the model to replace compiler diagnostics.
- Validate that referenced files and line ranges exist in the reviewed revision.
- Avoid duplicate findings and unsupported claims.
- Do not automatically modify files in the first code-review release.
- Capture user feedback so evaluation can measure false positives and useful findings.

### 6.7 Unit-test generation module

Inputs:

- Selected class/method and containing project.
- Interfaces, constructor dependencies and relevant implementation details.
- Existing test project and sample tests.
- Existing test framework, naming and mocking conventions.

Workflow:

1. Analyse method signature, branches, inputs, outputs, exceptions and dependencies.
2. Find related tests and repository conventions.
3. Ask the model for a test scenario plan before asking it to generate source files.
4. Review scenario coverage for normal, negative, boundary, null, exception and asynchronous cases as applicable.
5. Generate candidate tests in a temporary workspace/worktree, not directly in the user's active working tree.
6. Validate paths and generated file scope.
7. Build the relevant test project.
8. Run the new tests and then the relevant existing test suite.
9. Permit a small bounded repair loop (maximum two automatic retry cycles initially); stop and show errors if still failing.
10. Show generated test files, scenarios, build results, test results and coverage where available.
11. Ask for approval before copying changes into the feature worktree or preparing a commit.

Rules:

- If the target project already uses NUnit, MSTest or another framework, preserve it.
- If no test framework exists, use xUnit for the initial default and Moq where it fits.
- Do not invent business requirements. If expected behaviour is ambiguous, label the uncertainty and ask the developer to confirm.
- Passing tests do not prove test quality. Avoid tautological assertions and tests that merely mirror the implementation.
- Do not change production code to make generated tests pass unless the developer separately approves a code-fix task.

### 6.8 Execution service

Purpose: run a small, controlled set of development commands.

Initial allowlist:

- Repository inspection commands such as `git status`, `git diff`, `git branch` and `git log`.
- `.NET` inspection/build/test/format commands such as `dotnet --info`, `dotnet restore`, `dotnet build`, `dotnet test` and `dotnet format --verify-no-changes`.

Execution controls:

- Use `ProcessStartInfo` with executable and argument lists; never concatenate model-provided shell text into a command line.
- No arbitrary PowerShell, CMD, script, package manager or executable commands from model output.
- Enforce working-directory allowlists, timeouts, cancellation, output size limits and exit-code checks.
- Run without administrator privileges.
- Do not pass environment variables containing credentials into build/test processes unless absolutely required and explicitly approved.
- Redact secrets from logs.
- Persist command name, sanitized arguments, start/end time, exit code and bounded output.

**Isolation warning:** MSBuild targets, test assemblies and package restore/build hooks can execute code. A path allowlist does not make an untrusted repository safe. The MVP may run only repositories the developer owns or explicitly trusts. Before analysing untrusted repositories, add a properly restricted container/sandbox with no host secrets and restricted network access. Docker is optional for the personal MVP, but sandboxing is a required future security gate for untrusted code.

### 6.9 Git operations module

Initial scope: local Git first; remote push and pull-request support only after local workflow is stable.

Required operations:

- Inspect repository status and current branch.
- Inspect base-to-feature diff.
- Create an AI feature branch with a predictable prefix such as `ai/`.
- Create and manage a separate Git worktree for AI changes.
- Stage only an explicit, approved file list.
- Commit with a generated message after approval.
- Push only the approved feature branch after separate approval.
- Optionally create a pull request through GitHub CLI after the user has configured GitHub authentication.

Safety rules:

- If the source repository has uncommitted developer changes, do not reset, checkout, clean, stash or overwrite them automatically.
- Use a separate worktree for AI modifications.
- Never run `git push --force`, delete branches, rewrite history or change remote configuration automatically.
- Never push directly to `main`, `master` or another protected/default branch.
- Display the full diff and the exact branch/remote before approval.
- Require explicit approval to commit and explicit approval to push. Pull-request creation is a separate user-approved action.
- Do not automatically merge a pull request.
- Record every operation and its result in the audit history.

---

## 7. End-to-end workflows and diagrams

### 7.1 Repository onboarding and intelligence flow

```mermaid
flowchart TD
    A[Developer selects local repository] --> B[Validate path and Git repository]
    B --> C{Repository trusted?}
    C -- No --> D[Stop execution features; explain sandbox requirement]
    C -- Yes --> E[Discover solution and project files]
    E --> F[Apply exclusion and secret filters]
    F --> G[Load project metadata and Roslyn workspace]
    G --> H[Build symbol/project dependency map]
    H --> I[Find existing tests and conventions]
    I --> J[Persist repository summary and scan metadata]
    J --> K[Show repository overview in dashboard]
```

### 7.2 Code-review flow

```mermaid
flowchart TD
    A[Developer selects repository and target diff] --> B[Check Git state and selected revisions]
    B --> C[Get changed files and diff]
    C --> D[Roslyn context extraction]
    D --> E[Run static analyzers]
    E --> F[Build bounded AI context]
    F --> G[Qwen2.5-Coder review]
    G --> H[Parse and validate structured findings]
    H --> I[Verify file paths, line ranges and evidence]
    I --> J[Deduplicate and combine diagnostics]
    J --> K[Persist review and show report]
    K --> L[Developer accepts, rejects or marks false positive]
```

### 7.3 Unit-test generation and validation flow

```mermaid
flowchart TD
    A[Developer selects class or method] --> B[Inspect project and existing tests]
    B --> C[Roslyn extracts signatures, branches and dependencies]
    C --> D[AI proposes scenario plan]
    D --> E[Validate scenarios with developer-visible summary]
    E --> F[AI generates candidate test files]
    F --> G[Write to isolated temporary worktree]
    G --> H[Build target test project]
    H --> I{Build succeeds?}
    I -- No --> R[Bounded repair attempt]
    R --> H
    I -- Yes --> J[Run new tests and relevant existing tests]
    J --> K{Tests pass?}
    K -- No --> R
    K -- Yes --> L[Optional coverage report]
    L --> M[Show tests, results and diff]
    M --> N{Developer approves applying changes?}
    N -- No --> O[Discard temporary output or retain as artifact]
    N -- Yes --> P[Copy approved patch into AI feature worktree]
```

### 7.4 Git approval flow

```mermaid
flowchart TD
    A[Validated changes ready] --> B[Create or use AI feature worktree]
    B --> C[Show branch, status and complete diff]
    C --> D{Approve file changes?}
    D -- No --> E[Reject or revise; no commit]
    D -- Yes --> F[Stage approved file list]
    F --> G[Run final build and tests]
    G --> H{All required checks pass?}
    H -- No --> I[Stop and show failures]
    H -- Yes --> J[Request explicit commit approval]
    J --> K{Commit approved?}
    K -- No --> E
    K -- Yes --> L[Create commit]
    L --> M[Show branch and commit details]
    M --> N{Push explicitly approved?}
    N -- No --> O[Leave local feature branch only]
    N -- Yes --> P[Push feature branch]
    P --> Q{Create PR approved and provider configured?}
    Q -- No --> S[Finish with remote branch link/details]
    Q -- Yes --> T[Create pull request]
    T --> S
```

### 7.5 Example user task flow

Developer request: **"Review OrderService, generate missing tests, run the tests and prepare a Git commit."**

1. Coordinator creates a task record and a fixed execution plan.
2. Repository manager validates repository and trust status.
3. Git module checks current branch and dirty state.
4. Code intelligence selects changed or requested source and dependencies.
5. Review module creates findings; it does not edit production code.
6. Test module produces a scenario plan and candidate test changes in a separate worktree.
7. Execution service builds and tests under configured limits.
8. UI shows all findings, generated files, build/test outcomes and complete diff.
9. Developer approves the change set.
10. Application asks separately for commit and push approval.
11. Git module records each operation and displays the resulting branch/commit/PR.

---

## 8. Database plan (SQLite)

Use one local database file for application metadata. Do not store repository source code, full prompts or credentials in the database by default.

### Initial tables / entities

| Entity | Purpose | Important information |
|---|---|---|
| Repository | Registered local repositories | Name, canonical path, Git remote metadata, trust state, last scan |
| RepositoryScan | Scan history | Start/end, discovered projects, files scanned, status, errors |
| ProjectSummary | Repository/project intelligence snapshot | Project path, target frameworks, dependencies, conventions, scan version |
| DeveloperTask | A user-requested task | Task type, title, repository, requested scope, current state |
| AgentRun | One model/workflow execution | Model, prompt version, status, duration, token/character estimates where available |
| AgentRunStep | Individual workflow step | Step type, state, timestamps, result summary and error |
| CodeReviewFinding | Code-review output | File/line, severity, confidence, evidence reference, disposition |
| TestGenerationRun | Test generation request | Target symbol, scenario plan, generated artifact references, status |
| TestExecution | Build/test run | Command category, exit code, duration, test totals and bounded output reference |
| GitOperation | Local/remote Git audit | Operation, repository, branch, commit, remote, outcome |
| ApprovalRequest | Human approval record | Action, exact scope, diff hash, requested/approved/rejected, timestamp |
| PromptVersion | Prompt traceability | Name, version, purpose, enabled state |
| ModelMetric | Local model performance | Model, request duration, prompt/response size, failure/timeout |
| Artifact | Generated report or patch metadata | Type, safe relative storage path, hash, created date |

### Database rules

- Use EF Core SQLite migrations.
- Keep the DB, logs and artifacts outside the source repository or add them to `.gitignore`.
- Store artifacts under an application-owned data directory, not arbitrary paths.
- Store hashes and references for large diffs/reports where practical.
- Add retention settings for old logs and temporary artifacts.
- Back up the SQLite file before migrations or destructive maintenance.
- Use transactions for state transitions and approval records.
- Avoid long-lived database write transactions while an LLM call or build/test operation is running.

### Search and memory decision

MVP: repository symbols, file/path lookup, Git diff, project references and SQLite FTS where useful.  
Later: local embeddings and a vector index only if a benchmark demonstrates that symbol/text retrieval is insufficient. No managed vector service is planned.

---

## 9. API and UI capability plan

The application will host the UI and a local Minimal API in one ASP.NET Core process. API route groups should follow the modules rather than being split into separate services.

| Route group (conceptual) | Main actions |
|---|---|
| System | Health, version, Ollama connectivity, model availability |
| Settings | Read/update local model and execution settings |
| Repositories | Register, list, validate, scan and inspect repositories |
| Intelligence | View solution/project summary, symbols and dependencies |
| Tasks | Create task, inspect state, cancel task, retrieve history |
| Reviews | Start review, list findings, update finding disposition |
| Tests | Create test-generation run, inspect scenario plan, retrieve test result |
| Executions | View build/test output and command status |
| Approvals | List pending approvals, approve or reject exact action scope |
| Git | Status, diff, create feature branch/worktree, commit, push, optional PR |

Do not expose a general-purpose endpoint that accepts an arbitrary command string or arbitrary filesystem path from the model.

---

## 10. Security, safety and privacy requirements

This is the highest-priority cross-cutting area because the application can inspect source files, execute build/test commands and change a Git repository.

### 10.1 Local application security

- Bind the application to loopback (`localhost`/`127.0.0.1`) by default; do not expose it to the LAN or internet.
- Use appropriate antiforgery protections for state-changing browser requests.
- Do not add remote authentication until remote access is intentionally designed.
- Keep the Ollama endpoint local and configurable; reject unexpected remote endpoints unless the developer deliberately configures them.
- Avoid logging complete prompts or source code by default.

### 10.2 Prompt injection and untrusted repository content

- Treat source files, comments, README files, issue text and test data as untrusted content, not instructions.
- System policy and application authorization must remain outside the model context and cannot be overridden by repository text.
- The model cannot ask the application to reveal environment variables, credentials or hidden files.
- Never send secrets to the model, even when inference is local; accidental log/history storage remains a risk.
- Validate every model-generated finding, path, patch and structured response.

### 10.3 Filesystem safeguards

- Enforce a registered-repository root boundary.
- Canonicalize paths and reject path traversal, absolute paths outside the worktree and symlinks/reparse points that escape the allowed root.
- Exclude secrets, binaries, generated folders and dependency caches by default.
- Use a separate temporary worktree for writes.
- Never overwrite the developer's active working tree without an explicit preview and approval.

### 10.4 Process execution safeguards

- Only application-defined commands may be executed.
- Do not execute commands supplied as free text by the model.
- No administrator privileges.
- Apply timeout, cancellation and output limits.
- Sanitize inherited environment variables and redact secrets.
- Treat build and test operations as code execution. Do not run untrusted repositories in the MVP.
- Before untrusted repository support, require a container/sandbox with restricted filesystem, network and credentials.

### 10.5 Git safeguards

- Do not reset, clean, stash or checkout over developer changes.
- Create an isolated worktree and feature branch.
- Only stage approved files.
- Commit, push and PR each require their own explicit approval.
- Never force push, rewrite history, merge PRs or push directly to the default/protected branch.
- Bind approval to the exact diff/branch/action. If the diff changes after approval, invalidate the approval and ask again.

### 10.6 Secret storage

No cloud keys are required for the MVP. For later GitHub authentication, use Git Credential Manager or GitHub CLI's secure credential handling. Do not store credentials in SQLite, source control, prompt templates or application logs. If an application-managed secret is ever needed, use Windows-protected storage or an OS credential manager.

---

## 11. Development phases and milestones

Deliver one milestone at a time. Each phase must build, run and pass its acceptance criteria before starting the next.

### Phase 0 — Environment verification and project foundation

**Goal:** confirm the machine and create a clean, buildable solution skeleton.

Tasks:

- Verify Visual Studio 2026 version and .NET 10 SDK installation.
- Verify Git for Windows and Ollama are available.
- Verify `qwen2.5-coder:7b` appears in Ollama's local model list and that the local server responds.
- Record baseline model latency, memory use and current context (observed 4096).
- Choose a development folder outside Windows/system directories.
- Create solution, project boundaries, central package/version strategy and `.gitignore`.
- Add application configuration and structured logging foundations.
- Create the first SQLite database and migration path.

**Deliverables:** solution structure, environment checklist, buildable host, empty dashboard, SQLite connection, Ollama connectivity status.

**Acceptance criteria:** solution builds; app starts locally; dashboard loads; Ollama health is shown accurately; SQLite database is created; no paid/cloud account is required.

### Phase 1 — Local dashboard, settings and task foundation

**Goal:** establish the application shell and reliable task lifecycle.

Tasks:

- Build the Blazor dashboard navigation and basic settings page.
- Implement local Minimal API route groups for health, settings and task status.
- Add SQLite entities for repositories, tasks, runs and run steps.
- Add in-process background queue and persisted task states.
- Implement cancellation, timeout and error-state reporting.
- Add Ollama model connection diagnostics.

**Deliverables:** dashboard shell, model status, persistent task history and background task lifecycle.

**Acceptance criteria:** create a sample task; observe its state transition; restart the app and still see task history; Ollama offline state is handled without crashing the app.

### Phase 2 — Repository Intelligence

**Goal:** make the assistant understand a local C# solution without modifying it.

Tasks:

- Register and validate a local repository.
- Discover solutions, projects, target frameworks and project references.
- Read repository conventions and configuration files.
- Apply folder, binary and secret exclusions.
- Load Roslyn workspaces and extract namespaces, types, methods, interfaces and symbols.
- Map classes to likely dependencies and related test files.
- Store scan summaries and show a repository/project explorer.
- Add a read-only “Ask about this repository” feature using bounded context.

**Deliverables:** repository scanner, Roslyn index/summary, repository explorer and read-only repository Q&A.

**Acceptance criteria:** correctly discover a sample multi-project .NET solution; show project references and key symbols; identify existing tests; do not read excluded directories/secrets; do not change any source files.

### Phase 3 — AI Code Review

**Goal:** review a Git diff and return verifiable findings.

Tasks:

- Select base and target revisions.
- Extract changed files and hunks.
- Run available deterministic .NET analyzers and formatting checks.
- Build compact context from changed symbols and relevant dependencies.
- Create and version code-review prompts.
- Request structured findings from Qwen.
- Validate findings, source paths, line ranges and evidence.
- Deduplicate AI and static-analysis findings.
- Add severity/confidence filters and accept/reject/false-positive feedback.
- Persist reports and prompt/model metadata.

**Deliverables:** code-review screen, finding model, review history and user feedback.

**Acceptance criteria:** review a known sample diff; findings point to real lines and evidence; malformed/invented paths are rejected; no files are modified; users can mark false positives and review history persists.

### Phase 4 — Unit Test Generation and validation

**Goal:** create useful test files and verify them with the actual .NET toolchain.

Tasks:

- Select class/method and discover current test project/framework.
- Use Roslyn to extract signatures, branches and dependencies.
- Generate an explicit scenario plan first.
- Generate xUnit/Moq tests when no existing framework dictates otherwise.
- Write candidate files to a temporary AI worktree.
- Validate output paths and ensure only allowed test files are changed.
- Run build and test through the allowlisted execution service.
- Add bounded repair attempts and preserve logs.
- Optionally integrate Coverlet coverage output.
- Show test results and diff; request approval before applying the change set.

**Deliverables:** test scenario planner, test generator, isolated artifact output, build/test runner and result screen.

**Acceptance criteria:** generated tests compile and run in a known sample project; existing tests remain passing; generated tests assert expected behaviour rather than only non-null/existence; failed generation does not alter the developer's working tree; no production changes are made without separate approval.

### Phase 5 — Git branch, commit, push and pull request

**Goal:** safely publish validated AI changes.

Tasks:

- Inspect source repository status and detect uncommitted changes.
- Create an AI-specific branch and separate Git worktree.
- Apply only approved patches/files.
- Display complete diff, branch and staged-file list.
- Re-run required build/test checks before commit.
- Add explicit commit approval and audit log.
- Add separate push approval and protect default branches.
- Support configured Git remote; optionally integrate GitHub CLI for PR creation.
- Handle authentication failure, remote rejection and branch conflict without destructive retry.

**Deliverables:** Git operations module, approval UI, operation audit and optional PR flow.

**Acceptance criteria:** never changes existing developer work; only the approved branch is pushed; commit/push require explicit approvals; main/master is blocked; failed push leaves a recoverable local branch; diff changes invalidate previous approval.

### Phase 6 — Hardening, evaluation and quality improvement

**Goal:** measure whether the assistant is useful and make it dependable.

Tasks:

- Create a benchmark repository with seeded bugs and expected review findings.
- Create a unit-test generation benchmark with known behavioural requirements.
- Track valid finding rate, false-positive rate, test build rate, test usefulness, execution duration and model latency.
- Add prompt regression tests and model-version tracking.
- Add retry budgets, concurrency limits and resource controls.
- Add database backup/retention and recovery checks.
- Add optional local sandboxing for repositories that are not fully trusted.
- Review dependency and license status.

**Deliverables:** evaluation report, regression suite, operational limits and documented safety review.

**Acceptance criteria:** benchmark results are repeatable; prompt/model changes are compared against a baseline; failure modes are visible; no task reports success when validation was skipped or failed.

### Phase 7 — Optional advanced capabilities

Only after Phases 0–6 are stable:

- Repository-specific memory and compact project summaries.
- Local semantic search or embeddings, only if retrieval benchmarks justify it.
- MCP server exposing a carefully curated set of read-only and approval-protected tools.
- GitHub Actions or another CI provider for remote validation.
- Separate security/performance review modules.
- Optional VS Code or Visual Studio integration.
- Optional model provider abstraction expansion if the local model proves insufficient.

These are optional enhancements, not MVP dependencies.

---

## 12. Quality strategy and success measures

Do not judge success by the number of generated files or the number of AI findings.

| Metric | Definition / target direction |
|---|---|
| Repository scan completeness | Expected solution, projects and source symbols discovered on benchmark repositories |
| Review precision | Proportion of AI findings that the developer confirms are valid |
| False-positive rate | Proportion of findings rejected as false positives; should decrease over time |
| Finding evidence validity | Findings with valid file/line/evidence references; target should be as close to 100% as possible |
| Test compilation rate | Generated test files that compile without manual correction |
| Test execution success | Generated tests that execute successfully against the target project |
| Test quality | Tests that fail when seeded defects are introduced, not only tests that pass on the current code |
| Regression safety | Existing tests still pass after generated tests are added |
| Git safety | Zero unapproved commits/pushes and zero overwrites of developer changes |
| Model latency | Median and slow-request duration for review and generation tasks |
| Local resource use | Peak RAM, CPU time and model availability while using Visual Studio and browser |
| Cost | No required model API expenditure in the MVP |

### Evaluation dataset

Create and maintain a small sample .NET solution that includes:

- Services with known null-handling, validation and exception issues.
- Async code with deliberate cancellation or concurrency problems.
- Repository interfaces and mockable dependencies.
- Existing xUnit tests, including good and weak examples.
- A deliberately seeded bug for mutation-style checks.
- Expected findings and expected unit-test scenarios maintained by the developer.

Run the same benchmark after changing the model, prompt, context-building logic or validation rules.

---

## 13. Risks and mitigations

| Risk | Why it matters | Mitigation |
|---|---|---|
| 7B model reasoning limitations | It can miss subtle bugs or invent findings | Narrow context, static analysis, evidence validation, benchmark suite and human review |
| CPU inference latency | Reviews/tests may take time | One task at a time, progress indicators, compact prompts, bounded output, cancellation |
| 4096-token context | Large diffs/repositories cannot fit | Chunk by symbol/file, summarize dependencies, process in stages; increase context only after benchmark |
| Weak tool/function calling | Model may emit invalid or unsafe actions | Do not rely on autonomous tool calls; application-owned workflow and allowlisted tools |
| Incorrect generated tests | Tests may pass without verifying behaviour | Scenario plan first, inspect assertions, seeded-defect evaluation, preserve human approval |
| Prompt injection in repository | Source comments or docs can try to influence the agent | Treat repository content as untrusted data; separate system policy; no permissions in model prompts |
| Arbitrary build/test execution | MSBuild and tests can execute code | Only trusted repositories in MVP; no admin; isolated worktree; add sandbox before untrusted repos |
| Secret exposure | Source/config may contain credentials | Pre-model secret/exclusion filters, local-only inference, redacted logs, no secret storage in SQLite |
| Accidental Git overwrite | Developer may have uncommitted work | Detect dirty state, use separate worktree, never reset/clean/stash automatically |
| Git push to wrong branch | Could publish unintended work | Feature-branch allowlist, branch validation, separate commit/push approvals, protected default branch |
| Large/complex repository | Whole solution may exceed time/context | Incremental scans, changed-code-first, indexed symbols, cache metadata |
| Package/API changes | AI libraries and provider connectors evolve | Pin package versions, verify official docs at implementation time, isolate adapters |
| SQLite contention | Long work could block writes | Keep DB transactions short; do not hold transactions during model/build operations |
| Model output format errors | JSON may be malformed or incomplete | Schema validation, repair once if safe, otherwise fail visibly |
| Unclear business expectations | Generated tests may invent behaviour | Label uncertainty and request developer clarification before generating assertions |

---

## 14. Cost plan

### Required ongoing cost

| Item | Expected MVP cost |
|---|---:|
| Ollama local inference | No per-token API charge |
| Qwen2.5-Coder 7B local model | No per-request API charge; uses local disk, RAM, CPU and electricity |
| .NET / Visual Studio Community where eligible / VS Code | No additional application runtime cost for this personal setup; respect applicable licensing terms |
| SQLite | No database server/license cost |
| Roslyn, xUnit, Moq, EF Core SQLite and Git | Open-source/free components; review each package license before use |
| Cloud model API | Not used in MVP |
| Hosted vector database | Not used |
| Hosted application/database | Not used |

The project is designed for effectively zero model API spend. Electricity, local storage, network access for package restore and any optional third-party subscription are not included in that statement.

### Cost-control rules

- No cloud fallback enabled by default.
- Limit concurrency to one model job initially.
- Avoid whole-repository prompts.
- Cache repository metadata and avoid reprocessing unchanged files.
- Add bounded retries and maximum generation attempts.
- Record local model latency and approximate prompt/response size.

---

## 15. Development setup checklist

### Required software

- [ ] Visual Studio 2026 with ASP.NET and web development workload.
- [ ] .NET 10 SDK installed and visible to the terminal and Visual Studio.
- [ ] Visual Studio Code (already available) with C# Dev Kit if desired.
- [ ] Git for Windows installed and configured with user name/email.
- [ ] Ollama installed and running.
- [ ] `qwen2.5-coder:7b` model available locally.
- [ ] SQLite support through the application package; optional SQLite DB browser for inspection.
- [ ] A dedicated development folder with sufficient free space.

### Optional tools

- [ ] GitHub CLI for pull-request creation after local Git operations work.
- [ ] Docker Desktop or another supported sandbox runtime for later untrusted-repository isolation. Do not make Docker a blocker for the trusted-repository MVP.
- [ ] Coverlet reporting tools for test coverage.
- [ ] A Markdown preview extension in VS Code.

### Environment verification items

- [ ] Confirm the .NET SDK version is 10.x.
- [ ] Confirm Visual Studio is version 18.0 or later.
- [ ] Confirm Ollama is reachable at the local endpoint.
- [ ] Confirm the selected model name exactly matches the installed Ollama tag.
- [ ] Record the baseline `ollama ps` output and model response time.
- [ ] Confirm the app can bind to localhost only.
- [ ] Confirm Git can inspect a test repository without requiring administrator privileges.
- [ ] Confirm there is enough disk space for model files, NuGet packages, build output and temporary worktrees.

### Suggested test repository

Start with a small personal C# repository rather than a large production repository. It should have:

- One solution and at least two projects, ideally a class library and an API/application project.
- A service with constructor-injected interfaces.
- At least one existing unit-test project.
- A few known defects or deliberately incomplete test cases.
- No client confidential source code, credentials or production secrets.

---

## 16. Recommended implementation order

Follow this exact dependency order:

1. Environment and solution bootstrap.
2. Local dashboard, SQLite, task lifecycle and Ollama health check.
3. Repository registration and read-only scanner.
4. Roslyn-based repository intelligence and bounded context builder.
5. AI code review with structured/validated findings.
6. Unit-test scenario planning and test generation in a temporary workspace.
7. Controlled build/test execution and validation.
8. Git worktree, feature branch and diff preview.
9. Explicitly approved commit and push; optional PR creation.
10. Evaluation, security hardening and optional advanced features.

Do not start Phase 3 until Phase 2's repository context is reliable. Do not start Phase 5 until generated tests can be built and validated. Do not enable remote push until approval and diff validation are working.

---

## 17. Instructions for the next ChatGPT session

Attach this Markdown document to a new chat and use the following handoff prompt.

> You are my senior C#/.NET solution architect and implementation partner. Read the attached **Personal AI Development Assistant — Full Development Plan** completely and treat it as the source of truth for the project.
>
> My confirmed environment is Windows, Visual Studio 2026, VS Code, .NET 10 target, Ollama and the local `qwen2.5-coder:7b` model, with 32 GB RAM, Intel Core Ultra 5 235U and integrated Intel graphics. The database is SQLite. I want a local-first solution with near-zero ongoing cost. Do not introduce Azure OpenAI, paid APIs, cloud databases, microservices or a vector database unless I explicitly approve a later change.
>
> Implement the project **one phase and one small, verifiable step at a time** in the order specified in the plan. Before writing code for a phase, explain the purpose, files/projects involved, NuGet dependencies and acceptance criteria. Then provide complete, buildable C# code with exact file paths and explain where each file belongs. Do not generate the entire solution in one response. Do not skip build/test verification steps. Keep package versions compatible with .NET 10 and verify current official documentation when APIs may have changed.
>
> Follow the security rules strictly: the model never receives unrestricted terminal, filesystem or Git authority; repository content is untrusted data; file writes happen in an isolated worktree; builds/tests run only for repositories I trust; commits, pushes and pull requests require explicit approval; never push or merge directly to main/master; never overwrite my existing working changes.
>
> Use Qwen2.5-Coder 7B locally through Ollama. Design prompts for a small model and its observed 4096-token runtime context: retrieve only relevant symbols and changed code, keep tasks bounded, validate model output, and never assume tool-calling output is safe. The C# application must control workflows and permissions.
>
> Start with **Phase 0 — Environment verification and project foundation**. First give me the setup verification checklist and the proposed solution/project structure. Do not jump ahead to code for later phases. Ask only for information that is genuinely required and is not already present in the plan.

---

## 18. Reference documentation

Check the official documentation again when implementation starts because package versions and APIs can change.

- [.NET support policy](https://dotnet.microsoft.com/en-us/platform/support/policy) — .NET release and lifecycle status.
- [Visual Studio 2026 release notes](https://learn.microsoft.com/en-us/visualstudio/releases/2026/release-notes) — .NET 10 / C# 14 support.
- [Install .NET on Windows](https://learn.microsoft.com/en-us/dotnet/core/install/windows) — SDK and Visual Studio compatibility.
- [Ollama API introduction](https://github.com/ollama/ollama/blob/main/docs/api/introduction.mdx) — local API endpoint and server basics.
- [Ollama OpenAI compatibility](https://github.com/ollama/ollama/blob/main/docs/api/openai-compatibility.mdx) — supported compatibility surface and its limitations.
- [Ollama Qwen2.5-Coder model library](https://ollama.com/library/qwen2.5-coder) — available model sizes and tags.
- [Microsoft.Extensions.AI / local AI quickstart](https://learn.microsoft.com/en-us/dotnet/ai/quickstarts/chat-local-model) — .NET abstractions for local AI.
- [Microsoft Agent Framework — Ollama provider](https://learn.microsoft.com/en-us/agent-framework/agents/providers/ollama) — optional later evaluation of agent framework integration.
- [Roslyn syntax trees](https://learn.microsoft.com/en-us/dotnet/csharp/roslyn-sdk/work-with-syntax) — C# compiler platform concepts.
- [EF Core SQLite provider](https://learn.microsoft.com/en-us/ef/core/providers/sqlite/) — SQLite integration and limitations.

---

## 19. Final scope statement

The first usable release is a **single-user, local C# development assistant** with repository intelligence, AI code review, unit-test generation and validation, and approval-controlled Git automation. It uses Ollama with Qwen2.5-Coder 7B, SQLite, Roslyn, ASP.NET Core Minimal APIs and Blazor on .NET 10.

The assistant should be treated as a developer productivity tool, not an autonomous engineer. The developer remains responsible for reviewing findings, confirming expected behaviour, approving changes and deciding what is pushed or merged.
---------------------------------------------------------------------
Provide git credentials here:
C:\Users\<username>\.devassistant\git-credentials.txt (create the .devassistant folder yourself):
[github.com]
username = your-github-username
token    = ghp_xxxxxxxxxxxxxxxxxxxx

