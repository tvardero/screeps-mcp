using System.Text.Json.Nodes;
using tvardero.ScreepsMcp.Tests.Infrastructure;

namespace tvardero.ScreepsMcp.Tests;

/// <summary>Calls the MCP tools through a real MCP client connected to the HTTP host.</summary>
public sealed class ToolTests
{
    private readonly ScreepsHostsFixture hosts;

    public ToolTests(ScreepsHostsFixture hosts)
    {
        this.hosts = hosts;
    }

    private Task<McpResult> CallAsync(string tool, Dictionary<string, object?>? arguments = null) =>
        McpResult.CallAsync(hosts.Mcp, tool, arguments);

    [Fact]
    public async Task ListTools_ReturnsAllTools()
    {
        var tools = await hosts.Mcp.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(26, tools.Count);
        foreach (var name in new[] { "upload_code", "get_console", "execute_command", "get_memory", "set_memory", "get_room_objects", "troubleshoot_bot" })
            Assert.Contains(tools, t => t.Name == name);
    }

    [Fact]
    public async Task GetGameTime_ReturnsTime()
    {
        var result = await CallAsync("get_game_time");

        Assert.False(result.IsError);
        Assert.Equal(12345, JsonNode.Parse(result.Text)?["time"]?.GetValue<int>());
    }

    [Fact]
    public async Task GetRoomObjects_ReturnsObjectsFromApi()
    {
        var result = await CallAsync("get_room_objects", new() { ["roomName"] = "W2N2", ["shard"] = "shard2" });

        Assert.False(result.IsError);
        Assert.Equal("source", JsonNode.Parse(result.Text)?["objects"]?[0]?["type"]?.ToString());
        Assert.Contains("shard=shard2", hosts.Fake.LastRequest("GET", "/api/game/room-objects")!.Query);
    }

    [Fact]
    public async Task GetRoomObjects_InvalidRoomName_ReturnsActionableError()
    {
        var result = await CallAsync("get_room_objects", new() { ["roomName"] = "nowhere" });

        Assert.True(result.IsError);
        Assert.Contains("Invalid room name 'nowhere'", result.Text);
    }

    [Fact]
    public async Task SetMemory_InvalidJson_ReturnsActionableError()
    {
        var result = await CallAsync("set_memory", new() { ["path"] = "a", ["value"] = "{bad" });

        Assert.True(result.IsError);
        Assert.Contains("not valid JSON", result.Text);
    }

    [Fact]
    public async Task GetMemory_WithPath_ReturnsValue()
    {
        var result = await CallAsync("get_memory", new() { ["path"] = "creeps.a" });

        Assert.False(result.IsError);
        Assert.Equal(42, JsonNode.Parse(result.Text)?["data"]?.GetValue<int>());
    }

    [Fact]
    public async Task ExecuteCommand_ReturnsResultFromWebSocket()
    {
        var result = await CallAsync("execute_command", new() { ["command"] = "Game.cpu.bucket" });

        Assert.False(result.IsError);
        Assert.Equal("result:Game.cpu.bucket", JsonNode.Parse(result.Text)?["results"]?[0]?.ToString());
    }

    [Fact]
    public async Task ExecuteCommand_WithoutWaiting_ReturnsNoResults()
    {
        var result = await CallAsync("execute_command", new() { ["command"] = "Game.time", ["waitSeconds"] = 0 });

        Assert.False(result.IsError);
        Assert.Empty(JsonNode.Parse(result.Text)!["results"]!.AsArray());
    }

    [Fact]
    public async Task ListBranches_RateLimited_ReportsReset()
    {
        var result = await CallAsync("list_branches");

        Assert.True(result.IsError);
        Assert.Contains("Rate limit exceeded", result.Text);
    }

    [Fact]
    public async Task GetMemorySegment_OutOfRange_ReturnsActionableError()
    {
        var result = await CallAsync("get_memory_segment", new() { ["segment"] = 100 });

        Assert.True(result.IsError);
        Assert.Contains("between 0 and 99", result.Text);
    }

    [Fact]
    public async Task AnalyzePerformance_IncludesLatestCpuSample()
    {
        var result = await CallAsync("analyze_performance");

        Assert.False(result.IsError);
        Assert.Equal(12, JsonNode.Parse(result.Text)?["lastTick"]?["cpuUsed"]?.GetValue<int>());
    }
}
