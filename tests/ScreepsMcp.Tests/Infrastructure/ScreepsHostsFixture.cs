using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using ModelContextProtocol.Client;

[assembly: AssemblyFixture(typeof(tvardero.ScreepsMcp.Tests.Infrastructure.ScreepsHostsFixture))]

namespace tvardero.ScreepsMcp.Tests.Infrastructure;

/// <summary>
/// Created once for the whole test run: the fake Screeps server, the HTTP host under test (in memory),
/// an HTTP client for the REST endpoints and an MCP client connected to the host's /mcp endpoint.
/// </summary>
public sealed class ScreepsHostsFixture : IAsyncLifetime
{
    private ScreepsHttpFactory factory = null!;

    public FakeScreepsServer Fake { get; } = new();

    public HttpClient Http { get; private set; } = null!;

    public McpClient Mcp { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        await Fake.StartAsync();
        factory = new ScreepsHttpFactory(Fake.BaseAddress);
        Http = factory.CreateClient();
        Mcp = await McpClient.CreateAsync(new HttpClientTransport(
            new HttpClientTransportOptions { Endpoint = new Uri(Http.BaseAddress!, "mcp") },
            factory.CreateClient(),
            ownsHttpClient: true));

        await WaitForWebSocketAsync();
    }

    /// <summary>The console WebSocket connects in the background; wait until the host reports it.</summary>
    private async Task WaitForWebSocketAsync()
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < deadline)
        {
            var health = JsonNode.Parse(await Http.GetStringAsync("/health"));
            if (health?["webSocket"]?.ToString() == "connected") return;
            await Task.Delay(100);
        }
        throw new TimeoutException("The host's console WebSocket never connected to the fake server.");
    }

    public async ValueTask DisposeAsync()
    {
        await Mcp.DisposeAsync();
        Http.Dispose();
        await factory.DisposeAsync();
        await Fake.DisposeAsync();
    }

    private sealed class ScreepsHttpFactory : WebApplicationFactory<UploadCodeRequest>
    {
        private readonly Uri server;

        public ScreepsHttpFactory(Uri server)
        {
            this.server = server;
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Server"] = server.ToString(),
                ["Token"] = FakeScreepsServer.Token
            }));
        }
    }
}
