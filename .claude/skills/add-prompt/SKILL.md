---
name: add-prompt
description: Scaffold a new prompt template file in /Prompts for this repo. Use whenever an agent needs a new or additional LLM prompt — prompts must never be inline C# string literals.
---

# Add Prompt

Creates a new prompt template file under `/Prompts` at the repo root, following the shape the `PromptTemplate` loader in `GmailRagAssistant.Core` expects.

## Steps

1. Pick a `snake_case` file name describing what the prompt does, e.g. `email_classification.md`, matching the agent that will use it.
2. Create `Prompts/{name}.md` with:
   - A YAML front-matter block: `name`, a `model_hint` (e.g. `temperature: 0.2` for classification, higher for drafting prose), and an `output_shape` note (e.g. "JSON: { needsReply: bool, reason: string, priority: string }" or "plain text reply").
   - The prompt body below the front-matter, written with `{{placeholder}}` tokens for anything supplied at runtime (e.g. `{{emailBody}}`, `{{question}}`, `{{contextChunks}}`).
3. Do not put any API key, model name, or endpoint in the prompt file — those are config, not prompt content.
4. Reference the new prompt by file name (no extension) from the agent that uses it — never inline the text back into the `.cs` file.
5. Add/update the row in `README.md`'s "Agent map" table linking the agent to this prompt file.
