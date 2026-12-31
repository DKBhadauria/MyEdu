namespace GmailRagAssistant.McpServer.Documents;

/// <summary>
/// Splits text into overlapping chunks. Chunk sizes are expressed in "tokens" per config
/// (Rag:ChunkSizeTokens / Rag:ChunkOverlapTokens) but approximated as ~4 characters per token,
/// which is close enough for a lightweight local chunker without pulling in a real tokenizer.
/// </summary>
public static class TextChunker
{
    private const int CharsPerToken = 4;

    public static IReadOnlyList<string> Chunk(string text, int chunkSizeTokens, int chunkOverlapTokens)
    {
        var chunkSizeChars = Math.Max(1, chunkSizeTokens * CharsPerToken);
        var overlapChars = Math.Clamp(chunkOverlapTokens * CharsPerToken, 0, chunkSizeChars - 1);
        var stepChars = chunkSizeChars - overlapChars;

        var chunks = new List<string>();
        for (var start = 0; start < text.Length; start += stepChars)
        {
            var length = Math.Min(chunkSizeChars, text.Length - start);
            var chunk = text.Substring(start, length).Trim();
            if (chunk.Length > 0)
            {
                chunks.Add(chunk);
            }

            if (start + length >= text.Length) break;
        }

        return chunks;
    }
}
