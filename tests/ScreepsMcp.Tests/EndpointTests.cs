using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using tvardero.ScreepsMcp.Tests.Infrastructure;

namespace tvardero.ScreepsMcp.Tests;

/// <summary>Calls the REST minimal APIs of the HTTP host, which talks to the fake Screeps server.</summary>
public sealed class EndpointTests
{
    private readonly ScreepsHostsFixture hosts;

    public EndpointTests(ScreepsHostsFixture hosts)
    {
        this.hosts = hosts;
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<JsonNode?> GetJsonAsync(string url)
    {
        var response = await hosts.Http.GetAsync(url, Ct);
        response.EnsureSuccessStatusCode();
        return JsonNode.Parse(await response.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task Health_ReportsConnectedWebSocket()
    {
        var health = await GetJsonAsync("/health");

        Assert.Equal("ok", health?["status"]?.ToString());
        Assert.True(health?["credentialsConfigured"]?.GetValue<bool>());
        Assert.Equal("connected", health?["webSocket"]?.ToString());
    }

    [Fact]
    public async Task User_ReturnsMappedUserInfo()
    {
        var user = await GetJsonAsync("/api/user");

        Assert.Equal("tester", user?["username"]?.ToString());
        Assert.Equal(3, user?["gclLevel"]?.GetValue<int>());
        Assert.Equal(3, user?["pixels"]?.GetValue<int>());
    }

    [Fact]
    public async Task GameTime_ReturnsTimeAndDefaultShard()
    {
        var time = await GetJsonAsync("/api/game-time");

        Assert.Equal(12345, time?["time"]?.GetValue<int>());
        Assert.Equal("shard0", time?["shard"]?.ToString());
    }

    [Fact]
    public async Task RoomObjects_ForwardsRoomShardAndToken()
    {
        var objects = await GetJsonAsync("/api/rooms/W1N1/objects?shard=shard3");

        Assert.Equal("source", objects?["objects"]?[0]?["type"]?.ToString());
        var request = hosts.Fake.LastRequest("GET", "/api/game/room-objects");
        Assert.NotNull(request);
        Assert.Contains("room=W1N1", request.Query);
        Assert.Contains("shard=shard3", request.Query);
        Assert.Equal(FakeScreepsServer.Token, request.Token);
    }

    [Fact]
    public async Task RoomStatus_InvalidRoomName_Returns400()
    {
        var response = await hosts.Http.GetAsync("/api/rooms/bad/status", Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Invalid room name", await response.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task Memory_Get_DecodesCompressedPayload()
    {
        var memory = await GetJsonAsync("/api/memory");

        Assert.Equal(1, memory?["data"]?["creeps"]?["a"]?.GetValue<int>());
    }

    [Fact]
    public async Task Memory_Set_SendsJsonValueAndShard()
    {
        var response = await hosts.Http.PostAsJsonAsync("/api/memory",
            new { path = "config.debug", value = "true", shard = "shard1" }, Ct);

        response.EnsureSuccessStatusCode();
        var body = JsonNode.Parse(hosts.Fake.LastRequest("POST", "/api/user/memory")!.Body);
        Assert.Equal("config.debug", body?["path"]?.ToString());
        Assert.True(body?["value"]?.GetValue<bool>());
        Assert.Equal("shard1", body?["shard"]?.ToString());
    }

    [Fact]
    public async Task Memory_Set_EmptyPath_Returns400()
    {
        var response = await hosts.Http.PostAsJsonAsync("/api/memory", new { path = "", value = "1" }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Code_UploadDirectory_SendsEveryModule()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            await File.WriteAllTextAsync(Path.Combine(directory.FullName, "main.js"), "module.exports.loop = () => {};", Ct);
            Directory.CreateDirectory(Path.Combine(directory.FullName, "lib"));
            await File.WriteAllTextAsync(Path.Combine(directory.FullName, "lib", "util.js"), "exports.x = 1;", Ct);

            var response = await hosts.Http.PostAsJsonAsync("/api/code", new { directory = directory.FullName, branch = "dev" }, Ct);

            response.EnsureSuccessStatusCode();
            var body = JsonNode.Parse(hosts.Fake.LastRequest("POST", "/api/user/code")!.Body);
            Assert.Equal("dev", body?["branch"]?.ToString());
            Assert.NotNull(body?["modules"]?["main"]);
            Assert.NotNull(body?["modules"]?["lib/util"]);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task Branches_EndpointRateLimit_Returns400WithResetTime()
    {
        var response = await hosts.Http.GetAsync("/api/branches/", Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var detail = await response.Content.ReadAsStringAsync(Ct);
        Assert.Contains("Rate limit exceeded", detail);
        Assert.Contains("Resets in", detail);
    }

    [Fact]
    public async Task Console_Execute_ReturnsResultDeliveredOverWebSocket()
    {
        var response = await hosts.Http.PostAsJsonAsync("/api/console", new { command = "Game.time", waitSeconds = 5 }, Ct);

        response.EnsureSuccessStatusCode();
        var result = JsonNode.Parse(await response.Content.ReadAsStringAsync(Ct));
        Assert.Equal("result:Game.time", result?["results"]?[0]?.ToString());
    }

    [Fact]
    public async Task Console_Get_ShowsLogsReceivedOverWebSocket()
    {
        await hosts.Http.PostAsJsonAsync("/api/console", new { command = "Memory.x", waitSeconds = 5 }, Ct);

        var console = await GetJsonAsync("/api/console");

        Assert.True(console?["available"]?.GetValue<bool>());
        Assert.Contains(console!["logs"]!.AsArray(), l => l?.ToString() == "ran: Memory.x");
    }

    [Fact]
    public async Task Token_ReturnsServerTokenInfo()
    {
        var info = await GetJsonAsync("/api/token");

        Assert.True(info?["token"]?["full"]?.GetValue<bool>());
        Assert.Equal(FakeScreepsServer.Token, hosts.Fake.WebSocketAuthTokens.FirstOrDefault());
    }
}
