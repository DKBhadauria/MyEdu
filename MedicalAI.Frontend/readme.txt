1. have to run these projects/APIs before testing:
    i.      FrontEnd        - dotnet run        (from folder location)
    ii.     BackEnd         - dotnet run        (from folder location)
    iii.    MCP server      - dotnet run        (from mcp folder)
    iv.     n8n             - n8n  (C:\NOUS_DK\POCs\MedicalAI\MedicalAI.Frontend)
    v.      VectorMemory    - python -m uvicorn qdrant_memory:app --reload      (from folder location)
    vi.     Ollama          - ollama serve      (C:\NOUS_DK\POCs\MedicalAI\MedicalAI.VectorMemory)
      