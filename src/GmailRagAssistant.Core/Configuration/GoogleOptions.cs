namespace GmailRagAssistant.Core.Configuration;

public sealed class GoogleOptions
{
    public const string SectionName = "Google";
    public string ClientId { get; set; } = string.Empty;
    public string ClientSecret { get; set; } = string.Empty;
}

public sealed class AzureStorageOptions
{
    public const string SectionName = "AzureStorage";
    public string ConnectionString { get; set; } = string.Empty;
    public string ContainerName { get; set; } = "documents";
}

public sealed class AzureSearchOptions
{
    public const string SectionName = "AzureSearch";
    public string Endpoint { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
    public string IndexName { get; set; } = "documents-index";
}

public sealed class RagOptions
{
    public const string SectionName = "Rag";
    public int ChunkSizeTokens { get; set; } = 500;
    public int ChunkOverlapTokens { get; set; } = 50;
    public int TopK { get; set; } = 5;
}

public sealed class EmailOptions
{
    public const string SectionName = "Email";
    public int MaxMessages { get; set; } = 100;
}

public sealed class McpOptions
{
    public const string SectionName = "Mcp";
    public string Endpoint { get; set; } = string.Empty;
}
