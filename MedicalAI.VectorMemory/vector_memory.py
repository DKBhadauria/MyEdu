import chromadb
from chromadb.utils import embedding_functions

client = chromadb.PersistentClient(path="./memory")

embedding_func = embedding_functions.OllamaEmbeddingFunction(
    url="http://localhost:11434/api/embeddings",
    model_name="nomic-embed-text"
)

collection = client.get_or_create_collection(
    name="medical_memory",
    embedding_function=embedding_func
)

while True:

    command = input("Command: ")

    if command == "add":

        text = input("Memory: ")

        collection.add(
            documents=[text],
            ids=[str(hash(text))]
        )

        print("Stored")

    elif command == "search":

        query = input("Search: ")

        results = collection.query(
            query_texts=[query],
            n_results=3
        )

        print(results)