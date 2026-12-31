---
name: add-agent
description: Scaffold a new agent in GmailRagAssistant.Agents, following this repo's pattern of one class per agent, prompt-file-backed, no inline prompt/secret literals. Use when adding a new LLM-calling capability to the app.
---

# Add Agent

Scaffolds a new agent class consistent with the existing agents (`EmailTriageAgent`, `EmailReplyDraftAgent`, `EmailQaAgent`, `RagIngestionAgent`, `RagQaAgent`).

## Steps

1. Ask (or infer from the request) the agent's name (`{Name}Agent`), what it does, and whether it needs a prompt (most do; purely deterministic pipelines like `RagIngestionAgent` don't).
2. If it needs a prompt, run the `add-prompt` skill first to create `Prompts/{snake_case_name}.md`.
3. Create `src/GmailRagAssistant.Agents/{Name}Agent.cs`:
   - Define a small interface `I{Name}Agent` with one primary method.
   - Constructor takes `ILlmRouter` (from `GmailRagAssistant.Core`) and any repositories it needs — never a raw `HttpClient`, API key, or model name.
   - If it has a prompt, load/render it via the `Core` prompt-template loader by name, then pass the rendered string to `ILlmRouter.CompleteAsync`.
   - No prompt text, API keys, connection strings, or model names as literals in this file — see `CLAUDE.md` invariants.
4. Register the agent in DI (`AddScoped<I{Name}Agent, {Name}Agent>()`) in the Web project's composition root.
5. Add a row for the new agent to the "Agent map" table in `README.md` (agent → prompt file → what triggers it in the UI).
6. If the agent is reachable from the UI, wire it into the relevant Blazor component — UI calls the agent interface only, never `LlmRouter` directly.
