from fastapi import FastAPI
from qdrant_client import QdrantClient
from qdrant_client.models import VectorParams, Distance
import ollama
import uuid

app = FastAPI()

# CONFIG
QDRANT_URL = "https://c524db8f-d726-4a0f-b5f0-6ae4085dd81e.australia-southeast1-0.gcp.cloud.qdrant.io"
QDRANT_API_KEY = "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJhY2Nlc3MiOiJtIiwic3ViamVjdCI6ImFwaS1rZXk6ZWM5YTdkYWUtNzQxZS00YzYyLThlN2EtNTdkMjQ4MWU2YzNjIn0.DkhBRq2gvzXjRi2t_n5i1OI3lum5Uw0chKe17uiplX0"

COLLECTION_NAME = "medical_memory"

client = QdrantClient(
    url=QDRANT_URL,
    api_key=QDRANT_API_KEY,
)

# CREATE COLLECTION IF NOT EXISTS
collections = client.get_collections().collections

exists = any(
    c.name == COLLECTION_NAME
    for c in collections
)

if not exists:

    client.create_collection(
        collection_name=COLLECTION_NAME,
        vectors_config=VectorParams(
            size=768,
            distance=Distance.COSINE
        )
    )

print("Qdrant Ready")


# EMBEDDING
def create_embedding(text):

    response = ollama.embeddings(
        model="nomic-embed-text",
        prompt=text
    )

    return response["embedding"]


# STORE MEMORY
@app.post("/store")

def store_memory(data: dict):

    text = data["text"]

    embedding = create_embedding(text)

    client.upsert(
        collection_name=COLLECTION_NAME,
        points=[
            {
                "id": str(uuid.uuid4()),
                "vector": embedding,
                "payload": {
                    "text": text
                }
            }
        ]
    )

    return {
        "status": "stored"
    }


# SEARCH MEMORY
@app.get("/search")

def search_memory(query: str):

    embedding = create_embedding(query)

    results = client.query_points(
        collection_name=COLLECTION_NAME,
        query=embedding,
        limit=3
    )

    memories = []

    for point in results.points:

        memories.append(
            point.payload["text"]
        )

    return {
        "query": query,
        "memories": memories
    }