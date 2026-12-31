# CLAUDE.md

Context for working on this repo. See `README.md` for human setup/run instructions — this file is for coding-agent context.

## What this is

A local .NET/C# app with two modes: **Email** (Gmail triage + draft-only reply assistant) and **My Files** (RAG over uploaded documents/URLs in Azure). Full architecture: `src/` holds `Web` (Blazor UI only), `Agents` (business logic), `Core` (LlmRouter, config, prompt loader, SQLite), `McpServer` (Azure Blob/Search exposed as MCP tools).

## Hard invariants — do not violate these

1. **Never send email automatically.** The only Gmail write operation allowed anywhere in this codebase is `Users.Drafts.Create`. Never call `Users.Messages.Send` or any equivalent. Drafts are for the user to review and send manually from Gmail.
2. **No prompt text as C# string literals.** All LLM prompts live in `/Prompts/*.md` as templates with `{{placeholders}}`, loaded at runtime via the prompt loader in `GmailRagAssistant.Core`. Agents reference prompts by name, never inline text.
3. **No secrets or model names as C# literals.** API keys, connection strings, endpoints, and model names are always read through `IOptions<T>`/`IConfiguration`. Real secret values live only in `src/GmailRagAssistant.Web/appsettings.Development.json` (gitignored, filled in locally by the user) or environment variables — never in `appsettings.json` (committed) or hardcoded in a `.cs` file.
4. **UI has no business logic.** `GmailRagAssistant.Web` only renders UI and calls agents in `GmailRagAssistant.Agents`. It never calls `LlmRouter`, Gmail APIs, or Azure SDKs directly.
5. **Everything must stay on free tiers.** Groq → Gemini → OpenRouter is the LLM fallback chain (in that priority order) with Polly retry per provider before failing over. Azure usage must stay within Blob Storage free allowance and AI Search F0 tier limits.

## Where things live

- `Prompts/` — one `.md` template per agent prompt (`email_classification.md`, `email_reply_draft.md`, `email_qa.md`, `rag_qa.md`).
- `src/GmailRagAssistant.Agents/` — one file per agent: `EmailTriageAgent`, `EmailReplyDraftAgent`, `EmailQaAgent`, `RagIngestionAgent`, `RagQaAgent`.
- `src/GmailRagAssistant.Core/` — `LlmRouter` + provider clients (`GroqClient`, `GeminiClient`, `OpenRouterClient`), `IOptions` config classes, SQLite data access, prompt template loader.
- `src/GmailRagAssistant.McpServer/` — MCP server exposing `upload_document`, `list_documents`, `delete_document`, `search_documents` tools backed by Azure Blob Storage + Azure AI Search.
- Config keys: `Groq:*`, `Gemini:*`, `OpenRouter:*`, `Google:*` (OAuth), `AzureStorage:*`, `AzureSearch:*` — see README for the full list and how to fill them into `appsettings.Development.json`.

## Conventions

- New capability that calls an LLM → add an agent in `Agents/` + a prompt file in `Prompts/` (see `.claude/skills/add-agent` and `.claude/skills/add-prompt`).
- New Azure-backed capability → add a tool to the MCP server, not a direct SDK call from an agent.
- Keep `README.md` in sync with any change to setup steps, config keys, or the agent map — it's documentation of record for a human, not just this file.
