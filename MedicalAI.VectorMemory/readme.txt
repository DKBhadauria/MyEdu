How qdrant_memory.py works:
>>
This file is a small FastAPI service that stores and retrieves text memories in a Qdrant vector database using embeddings.

1. Setup and initialization
FastAPI() creates a web service.
QdrantClient(...) connects to your Qdrant cloud instance using:
QDRANT_URL
QDRANT_API_KEY
It checks whether the collection medical_memory exists, and if not, creates it with:
size=768
distance=Distance.COSINE
That means Qdrant is ready to store 768-dimensional vectors and search by cosine similarity.

2. Embedding generation
The function create_embedding(text) uses ollama.embeddings(...):

It sends the text to the nomic-embed-text model.
It returns the embedding vector from the response.
In real life, this is the key step that turns raw text into a numeric vector that Qdrant can index and compare.

3. Storing memory
The endpoint POST /store does this:

Accepts JSON body with {"text": "..."}.
Generates an embedding for that text.
Inserts a new point into Qdrant with:
a UUID id
the vector embedding
payload containing the original text
So every stored memory becomes a vector entry in the medical_memory collection.

4. Searching memory
The endpoint GET /search?query=... does this:

Converts the query string into an embedding.
Queries Qdrant for the top 3 nearest points.
Returns the text payload of those closest stored memories.
That means when someone asks a question, the system returns the most semantically similar stored text entries.

Real-world behavior
A client sends HTTP requests to this service.
For /store, the service saves a semantic vector of the text.
For /search, the service finds stored texts whose embeddings are closest to the query embedding.
The combination gives a simple “vector memory” system: store text, then retrieve similar text later.