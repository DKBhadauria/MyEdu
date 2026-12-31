using Microsoft.Extensions.Options;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using GmailRagAssistant.Core.Configuration;

namespace GmailRagAssistant.Agents.Rag;

/// <summary>
/// Thin MCP client wrapper connecting to the in-process Azure Blob/AI Search MCP server (see
/// GmailRagAssistant.McpServer.Tools.AzureRagTools). This is the only place the RAG agents reach
/// Blob Storage/AI Search - always through MCP tool calls, never a direct Azure SDK call.
/// </summary>
public interface IMcpRagClient
{
    Task<string> CallToolAsync(string toolName, IReadOnlyDictionary<string, object?> arguments, CancellationToken cancellationToken = default);
}

public sealed class McpRagClient : IMcpRagClient
{
    private readonly McpOptions _options;
    private McpClient? _client;
    private readonly SemaphoreSlim _connectLock = new(1, 1);

    public McpRagClient(IOptions<McpOptions> options)
    {
        _options = options.Value;
    }

    public async Task<string> CallToolAsync(string toolName, IReadOnlyDictionary<string, object?> arguments, CancellationToken cancellationToken = default)
    {
        var client = await GetClientAsync(cancellationToken);
        var result = await client.CallToolAsync(toolName, arguments, cancellationToken: cancellationToken);

        if (result.IsError == true)
        {
            var errorText = string.Join("; ", result.Content.OfType<TextContentBlock>().Select(c => c.Text));
            throw new InvalidOperationException($"MCP tool '{toolName}' failed: {errorText}");
        }

        return string.Join("\n", result.Content.OfType<TextContentBlock>().Select(c => c.Text));
    }

    private async Task<McpClient> GetClientAsync(CancellationToken cancellationToken)
    {
        if (_client is not null) return _client;

        await _connectLock.WaitAsync(cancellationToken);
        try
        {
            _client ??= await McpClient.CreateAsync(
                new HttpClientTransport(new HttpClientTransportOptions
                {
                    Endpoint = new Uri(_options.Endpoint),
                    Name = "GmailRagAssistant.McpServer"
                }),
                cancellationToken: cancellationToken);

            return _client;
        }
        finally
        {
            _connectLock.Release();
        }
    }
}
