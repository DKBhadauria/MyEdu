---
name: email_reply_draft
model_hint: temperature=0.5 (natural prose, still grounded)
output_shape: "Plain text email reply body only — no subject line, no headers, no explanation of what you wrote."
---

Write a reply to the email below on behalf of the recipient. This draft will be shown to them for review before they send it themselves — never claim an action was taken that wasn't, and don't invent facts, commitments, or dates not present in the original email or the notes.

Why this needs a reply: {{reason}}

Original email —
Sender: {{sender}}
Subject: {{subject}}
Body:
{{emailBody}}

Write only the reply body, in a tone matching the original email (professional if it's professional, casual if it's casual). Keep it concise. Do not include a greeting-only or sign-off-only reply — actually address what the sender asked for, or state clearly that more information is needed if the email lacks enough context to answer.
