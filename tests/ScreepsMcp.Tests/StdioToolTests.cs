using ModelContextProtocol.Client;
using tvardero.ScreepsMcp.Tests.Infrastructure;

namespace tvardero.ScreepsMcp.Tests;

/// <summary>Starts the stdio host as a child process and talks to it over stdin/stdout.</summary>
public sealed class StdioToolTests : IAsyncLifetime
{
    private readonly ScreepsHostsFixture hosts;
    private McpClient client = null!;

    public StdioToolTests(ScreepsHostsFixture hosts)
    {
        this.hosts = hosts;
    }

    public async ValueTask InitializeAsync()
    {
        var dll = FindStdioHostDll();
        client = await McpClient.CreateAsync(new StdioClientTransport(new StdioClientTransportOptions
        {
            Command = "dotnet",
            Arguments = [dll],
            EnvironmentVariables = new Dictionary<string, string?>
            {
                ["SCREEPS_SERVER"] = hosts.Fake.BaseAddress.ToString(),
                ["SCREEPS_TOKEN"] = FakeScreepsServer.Token
            }
        }), cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// The stdio host needs its own dependency set, so it is started from its own build output
    /// (src/ScreepsMcp.Stdio/bin/{configuration}/{tfm}), which the project reference builds first.
    /// </summary>
    private static string FindStdioHostDll()
    {
        var outputDirectory = new DirectoryInfo(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar));
        var targetFramework = outputDirectory.Name;
        var configuration = outputDirectory.Parent!.Name;

        var root = outputDirectory;
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "global.json"))) root = root.Parent;
        Assert.NotNull(root);

        var dll = Path.Combine(root.FullName, "src", "ScreepsMcp.Stdio", "bin", configuration, targetFramework, "ScreepsMcp.Stdio.dll");
        Assert.True(File.Exists(dll), $"Stdio host not found at {dll}");
        return dll;
    }

    public async ValueTask DisposeAsync() => await client.DisposeAsync();

    [Fact]
    public async Task ListTools_ReturnsAllTools()
    {
        var tools = await client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(26, tools.Count);
    }

    [Fact]
    public async Task GetGameTime_ReturnsTimeFromFakeServer()
    {
        var result = await McpResult.CallAsync(client, "get_game_time");

        Assert.False(result.IsError);
        Assert.Contains("12345", result.Text);
    }

    [Fact]
    public async Task GetRoomStatus_InvalidRoomName_ReturnsActionableError()
    {
        var result = await McpResult.CallAsync(client, "get_room_status", new() { ["roomName"] = "x" });

        Assert.True(result.IsError);
        Assert.Contains("Invalid room name", result.Text);
    }
}
