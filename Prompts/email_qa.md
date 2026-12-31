---
name: email_qa
model_hint: temperature=0.2 (factual, grounded answers)
output_shape: "Plain text answer. Start with a direct yes/no when the question is a yes/no question, then a short summary/explanation."
---

Answer the question below using only the emails listed here (the user's most recent {{emailCount}} messages). If the answer isn't in these emails, say so plainly instead of guessing.

Emails (most recent first):
{{emailSnapshot}}

Question: {{question}}

If the question asks whether an email exists or was received (e.g. "did I get an email from X" or "anything about Y"), answer with a clear "Yes" or "No" first, then — if yes — a short summary of the relevant email(s) including sender and subject.
