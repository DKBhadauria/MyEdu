# Gmail RAG Assistant

A personal, local-only .NET/C# app that:

1. **Email mode** — scans the latest 100 messages in your Gmail inbox, figures out which ones need a reply, and writes a draft for each. Drafts are created directly in your Gmail **Drafts** folder via the Gmail API and are **never sent automatically** — you review and hit Send yourself. You can also ask it natural-language questions about your recent email (e.g. "did I get anything from Acme Corp?") and it answers from a local cache, with summaries.
2. **My Files mode** — upload PDFs, Excel, Word docs, or images (or paste a URL) to build a personal knowledge base backed by Azure Blob Storage + Azure AI Search, then ask questions answered via RAG (retrieval-augmented generation) with source citations. Images are stored but not indexed for search (no OCR).

Everything runs on free tiers: Groq / Google Gemini / OpenRouter for LLMs (with automatic fallback if one is rate-limited or down), Azure Blob Storage + Azure AI Search free tier for documents, and the Gmail API (OAuth — never scraped, never auto-login) for email.

## Project structure

| Project / folder | Purpose |
|---|---|
| `src/GmailRagAssistant.Web` | Blazor Server UI only — chat, mode switch, pending-replies panel, upload/add-URL controls. No business logic. |
| `src/GmailRagAssistant.Agents` | One class per agent (email triage, reply drafting, email Q&A, RAG ingestion, RAG Q&A). Agents are the only callers of the LLM router and the only things the UI talks to. |
| `src/GmailRagAssistant.Core` | Shared building blocks: `LlmRouter`, provider clients (Groq/Gemini/OpenRouter), config option classes, SQLite data access, the `/Prompts` template loader. |
| `src/GmailRagAssistant.McpServer` | MCP server (official C# MCP SDK) exposing Azure Blob Storage + Azure AI Search as tools: `upload_document`, `list_documents`, `delete_document`, `search_documents`. |
| `src/GmailRagAssistant.Tests` | Unit tests, plus Playwright end-to-end tests (added later). |
| `Prompts/` | One template file per agent prompt — no prompt text lives inside `.cs` files. |
| `.claude/skills/` | Repo-specific Claude Code skills for scaffolding new agents/prompts consistently. |

## Agent map

| Agent | Prompt file | Triggered by |
|---|---|---|
| `EmailTriageAgent` | `Prompts/email_classification.md` | "Refresh latest 100 emails" button |
| `EmailReplyDraftAgent` | `Prompts/email_reply_draft.md` | Automatically for each email `EmailTriageAgent` flags as needing a reply |
| `EmailQaAgent` | `Prompts/email_qa.md` | Any question typed in Email mode |
| `RagIngestionAgent` | *(none — deterministic pipeline)* | File upload or "Add URL" in My Files mode |
| `RagQaAgent` | `Prompts/rag_qa.md` | Any question typed in My Files mode |

## Setup

### Prerequisites
- .NET 9 SDK
- (Later, for URL ingestion) `dotnet tool run playwright install chromium` — run once from `src/GmailRagAssistant.Web`

### Free-tier accounts/credentials you'll need
1. **Google Cloud project** — enable the Gmail API, create an OAuth 2.0 Desktop app client (Client ID + Secret). Free.
2. **Groq** — sign up at console.groq.com, create an API key. Free tier, generous rate limits.
3. **Google AI Studio (Gemini)** — create a free API key at aistudio.google.com. Used both as an LLM fallback and for free embeddings (`text-embedding-004`).
4. **OpenRouter** — create a free API key at openrouter.ai for the free-tier model fallback.
5. **Azure free account** — gives 5GB Blob Storage and an Azure AI Search F0 tier (free forever: 50MB / 3 indexes / 10k docs) for the first 12 months.

### Configure secrets locally
Open `src/GmailRagAssistant.Web/appsettings.Development.json` and fill in the empty string values:
```json
{
  "Google": { "ClientId": "...", "ClientSecret": "..." },
  "Groq": { "ApiKey": "..." },
  "Gemini": { "ApiKey": "..." },
  "OpenRouter": { "ApiKey": "..." },
  "AzureStorage": { "ConnectionString": "..." },
  "AzureSearch": { "Endpoint": "...", "ApiKey": "..." }
}
```
This file is already in `.gitignore` (only `appsettings.json`, which holds no secrets, is committed) so your real keys never risk being pushed to a shared repo. Every key above can also be set as an environment variable using double-underscore section separators, e.g. `Groq__ApiKey`, if you ever deploy this instead of running it locally.

## How to run
```
dotnet run --project src/GmailRagAssistant.Web
```
- First run opens a browser window for Google OAuth consent; the refresh token is cached locally so you won't be asked again.
- Local data (email cache, classifications, drafts, document/chunk metadata) lives in a SQLite file next to the Web project.
- Use the "Refresh latest 100 emails" button to re-sync from Gmail on demand (the app does not poll continuously, to stay within free API quotas).

## Free-tier limits cheat sheet
| Service | Free limit |
|---|---|
| Groq | High request-per-minute limits on supported models (check console.groq.com for current numbers) |
| Gemini free tier | Rate-limited per-minute/per-day (check aistudio.google.com/app/apikey for current numbers) |
| OpenRouter free models | Free-tagged models only, shared low rate limit |
| Azure Blob Storage | 5GB (LRS, hot tier) free for the first 12 months on a new Azure account |
| Azure AI Search (F0) | 50MB storage, 3 indexes, 10,000 documents — free forever |
| Gmail API | Generous daily quota; this app only calls it on-demand via "Refresh" |

## Extending the app
Use the `.claude/skills/add-agent` and `.claude/skills/add-prompt` skills to scaffold new agents/prompts consistently with the patterns above.
