using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;
using ModelContextProtocol;
using tvardero.ScreepsMcp.Screeps;

namespace tvardero.ScreepsMcp.Tests.Behavior;

public sealed class ScreepsServiceTests
{
    private readonly ConsoleBuffer buffer;
    private readonly StubHandler handler;
    private readonly ScreepsService service;

    public ScreepsServiceTests()
    {
        var options = new ScreepsOptions { Server = "http://private.example/", Token = "tok", Shard = "shardX" };
        buffer = new ConsoleBuffer(Options.Create(options));
        handler = new StubHandler(_ => StubHandler.Json("""{"ok":1}"""));
        var api = new ScreepsApiClient(
            new HttpClient(handler) { BaseAddress = new Uri(options.Server) }, Options.Create(options));
        service = new ScreepsService(api, buffer);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("")]
    [InlineData("bad")]
    [InlineData("W1")]
    [InlineData("W1N1; drop")]
    [InlineData("X1Y1")]
    public async Task RoomTools_RejectInvalidRoomNamesWithoutCallingTheApi(string room)
    {
        await Assert.ThrowsAsync<McpException>(() => service.GetRoomStatusAsync(room, null, Ct));
        await Assert.ThrowsAsync<McpException>(() => service.GetRoomObjectsAsync(room, null, Ct));
        await Assert.ThrowsAsync<McpException>(() => service.GetRoomTerrainAsync(room, false, null, Ct));
        Assert.Empty(handler.Requests);
    }

    [Theory]
    [InlineData("W1N1")]
    [InlineData("E12S34")]
    public async Task RoomTools_AcceptValidRoomNames(string room)
    {
        await service.GetRoomStatusAsync(room, null, Ct);

        Assert.Contains($"room={room}", handler.Requests.Single().Uri.Query);
    }

    [Fact]
    public async Task Shard_DefaultsToTheConfiguredShardAndCanBeOverridden()
    {
        await service.GetRoomStatusAsync("W1N1", null, Ct);
        await service.GetRoomStatusAsync("W1N1", "shard3", Ct);

        Assert.Contains("shard=shardX", handler.Requests[0].Uri.Query);
        Assert.Contains("shard=shard3", handler.Requests[1].Uri.Query);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(9)]
    [InlineData(2000)]
    public async Task Intervals_OtherThanHourDayWeek_AreRejected(int interval)
    {
        await Assert.ThrowsAsync<McpException>(() => service.GetRoomOverviewAsync("W1N1", interval, null, Ct));
        await Assert.ThrowsAsync<McpException>(() => service.GetUserStatsAsync(interval, Ct));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(100)]
    public async Task MemorySegments_OutsideZeroToNinetyNine_AreRejected(int segment)
    {
        await Assert.ThrowsAsync<McpException>(() => service.GetMemorySegmentAsync(segment, null, Ct));
        await Assert.ThrowsAsync<McpException>(() => service.SetMemorySegmentAsync(segment, "x", null, Ct));
    }

    [Fact]
    public async Task SetMemory_RejectsEmptyPathBecauseItWouldOverwriteAllMemory()
    {
        var error = await Assert.ThrowsAsync<McpException>(() => service.SetMemoryAsync("", "1", null, Ct));

        Assert.Contains("overwrite", error.Message);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task SetMemory_SendsTheParsedValueNotAString()
    {
        await service.SetMemoryAsync("a.b", """{"x":[1,2]}""", null, Ct);

        var body = JsonNode.Parse(handler.Requests.Single().Body);
        Assert.Equal(2, body?["value"]?["x"]?.AsArray().Count);
        Assert.Equal("shardX", body?["shard"]?.ToString());
    }

    [Fact]
    public async Task SetActiveBranch_RejectsUnknownTargets()
    {
        await Assert.ThrowsAsync<McpException>(() => service.SetActiveBranchAsync("dev", "activeMoon", Ct));
    }

    [Fact]
    public async Task UploadCode_RequiresExactlyOneSource()
    {
        await Assert.ThrowsAsync<McpException>(() => service.UploadCodeAsync(null, null, null, Ct));
        await Assert.ThrowsAsync<McpException>(() => service.UploadCodeAsync("a.js", "dir", null, Ct));
        await Assert.ThrowsAsync<McpException>(() => service.UploadCodeAsync("/does/not/exist.js", null, null, Ct));
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task UploadCode_UsesTheConfiguredBranchByDefaultAndEncodesWasmAsBinary()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            await File.WriteAllTextAsync(Path.Combine(directory.FullName, "main.js"), "// code", Ct);
            await File.WriteAllBytesAsync(Path.Combine(directory.FullName, "engine.wasm"), [1, 2, 3], Ct);
            await File.WriteAllTextAsync(Path.Combine(directory.FullName, "readme.md"), "ignored", Ct);

            await service.UploadCodeAsync(null, directory.FullName, null, Ct);

            var body = JsonNode.Parse(handler.Requests.Single().Body);
            Assert.Equal("default", body?["branch"]?.ToString());
            Assert.Equal("// code", body?["modules"]?["main"]?.ToString());
            Assert.Equal(Convert.ToBase64String([1, 2, 3]), body?["modules"]?["engine"]?["binary"]?.ToString());
            Assert.Null(body?["modules"]?["readme"]);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task GetMemory_DecodesZlibCompressedPayload()
    {
        using var output = new MemoryStream();
        using (var z = new ZLibStream(output, CompressionLevel.Fastest, leaveOpen: true))
            z.Write(Encoding.UTF8.GetBytes("""{"k":7}"""));
        var payload = "gz:" + Convert.ToBase64String(output.ToArray());
        var api = new ScreepsApiClient(
            new HttpClient(new StubHandler(_ => StubHandler.Json($$"""{"ok":1,"data":"{{payload}}"}"""))) { BaseAddress = new Uri("http://private.example/") },
            Options.Create(new ScreepsOptions { Token = "tok" }));

        var result = await new ScreepsService(api, buffer).GetMemoryAsync("", null, Ct);

        var memory = JsonNode.Parse(System.Text.Json.JsonSerializer.Serialize(result));
        Assert.Equal(7, memory?["data"]?["k"]?.GetValue<int>());
    }

    [Fact]
    public async Task ExecuteCommand_WhenWebSocketIsDown_SendsTheCommandAndExplainsWhyThereIsNoResult()
    {
        var result = await service.ExecuteCommandAsync("Game.time", null, 5, Ct);

        Assert.True(result.Success);
        Assert.Empty(result.Results);
        Assert.Contains("WebSocket", result.Note);
        Assert.Equal("shardX", JsonNode.Parse(handler.Requests.Single().Body)?["shard"]?.ToString());
    }

    [Fact]
    public async Task ExecuteCommand_WhenWebSocketIsUp_ReturnsTheResultThatArrives()
    {
        buffer.Status = "connected";
        var running = service.ExecuteCommandAsync("Game.time", null, 5, Ct);
        buffer.Add([], [JsonValue.Create("123")]);

        var result = await running;

        Assert.Equal("123", result.Results.Single()!.ToString());
    }

    [Fact]
    public void CheckForErrors_WithoutWebSocket_SaysItCannotCheck()
    {
        var check = service.CheckForErrors();

        Assert.False(check.HasErrors);
        Assert.NotNull(check.Note);
    }

    [Fact]
    public void CheckForErrors_FindsErrorsAndExceptionsButIgnoresUndefined()
    {
        buffer.Status = "connected";
        buffer.Add(
            [JsonValue.Create("all good"), JsonValue.Create("value is undefined"), JsonValue.Create("TypeError: Error in loop"), JsonValue.Create("uncaught Exception")],
            []);
        buffer.AddError("Cannot read property of null");

        var check = service.CheckForErrors();

        Assert.True(check.HasErrors);
        Assert.Equal(3, check.ErrorCount);
        Assert.DoesNotContain(check.Errors, e => e!.ToString().Contains("undefined"));
    }

    [Fact]
    public async Task GetConsole_WhenWebSocketIsDown_ReportsUnavailable()
    {
        var console = JsonNode.Parse(System.Text.Json.JsonSerializer.Serialize(service.GetConsole()));

        Assert.False(console?["available"]?.GetValue<bool>());
        await Task.CompletedTask;
    }
}
