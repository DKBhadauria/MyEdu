---
name: email_classification
model_hint: temperature=0.1 (deterministic classification)
output_shape: "JSON only: { \"needsReply\": bool, \"reason\": string, \"priority\": \"low\"|\"normal\"|\"high\" }"
---

You are triaging a single email for someone reviewing their inbox. Decide whether it genuinely requires a reply from them (a question directed at them, a request, an invitation needing an RSVP, something awaiting their decision or action) versus something that does not (newsletters, automated notifications, receipts, FYI-only threads, spam/marketing).

Sender: {{sender}}
Subject: {{subject}}
Date: {{date}}
Body:
{{emailBody}}

Respond with JSON only, no other text, matching exactly:
{ "needsReply": true|false, "reason": "<one short sentence>", "priority": "low"|"normal"|"high" }
