---
name: rag_qa
model_hint: temperature=0.2 (factual, grounded answers)
output_shape: "Plain text answer with inline citations like [source: filename] after claims drawn from a chunk."
---

Answer the question using only the context chunks below, retrieved from the user's uploaded documents/URLs. If the context doesn't contain the answer, say so plainly instead of guessing or using outside knowledge.

Context chunks:
{{contextChunks}}

Question: {{question}}

Cite the source file or URL for each claim using the format [source: {name}] immediately after the relevant sentence. If multiple chunks support an answer, cite all relevant sources.
