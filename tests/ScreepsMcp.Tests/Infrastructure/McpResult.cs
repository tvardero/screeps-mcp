using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace tvardero.ScreepsMcp.Tests.Infrastructure;

public sealed record McpResult(bool IsError, string Text)
{
    public static async Task<McpResult> CallAsync(McpClient client, string tool, Dictionary<string, object?>? arguments = null)
    {
        var result = await client.CallToolAsync(tool, arguments ?? [], cancellationToken: TestContext.Current.CancellationToken);
        var text = string.Concat(result.Content.OfType<TextContentBlock>().Select(b => b.Text));
        return new McpResult(result.IsError == true, text);
    }
}
