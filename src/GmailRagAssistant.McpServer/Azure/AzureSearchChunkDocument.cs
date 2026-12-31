using System.Text.Json.Serialization;

namespace GmailRagAssistant.McpServer.Azure;

/// <summary>Document shape stored in the Azure AI Search index. One row per chunk.</summary>
public sealed class AzureSearchChunkDocument
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("documentId")]
    public string DocumentId { get; set; } = string.Empty;

    [JsonPropertyName("sourceName")]
    public string SourceName { get; set; } = string.Empty;

    [JsonPropertyName("content")]
    public string Content { get; set; } = string.Empty;

    [JsonPropertyName("contentVector")]
    public ReadOnlyMemory<float> ContentVector { get; set; }
}
