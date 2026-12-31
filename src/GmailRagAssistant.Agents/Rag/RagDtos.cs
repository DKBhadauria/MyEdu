using System.Text.Json.Serialization;

namespace GmailRagAssistant.Agents.Rag;

// Mirrors the JSON shape returned by the MCP server's tools (GmailRagAssistant.McpServer.Azure).
// Kept as separate DTOs here (rather than referencing the McpServer project directly) since
// agents are only supposed to talk to that service through MCP tool calls, never a direct reference.

public sealed record DocumentSummaryDto(
    [property: JsonPropertyName("DocumentId")] string DocumentId,
    [property: JsonPropertyName("SourceName")] string SourceName,
    [property: JsonPropertyName("SourceType")] string SourceType,
    [property: JsonPropertyName("UploadedAt")] DateTimeOffset UploadedAt);

public sealed record SearchResultChunkDto(
    [property: JsonPropertyName("SourceName")] string SourceName,
    [property: JsonPropertyName("DocumentId")] string DocumentId,
    [property: JsonPropertyName("Content")] string Content,
    [property: JsonPropertyName("Score")] double Score);
