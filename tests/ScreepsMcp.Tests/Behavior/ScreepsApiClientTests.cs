using System.Net;
using Microsoft.Extensions.Options;
using ModelContextProtocol;
using tvardero.ScreepsMcp.Screeps;

namespace tvardero.ScreepsMcp.Tests.Behavior;

public sealed class ScreepsApiClientTests
{
    private static ScreepsApiClient CreateClient(StubHandler handler, ScreepsOptions options) =>
        new(new HttpClient(handler) { BaseAddress = new Uri(options.Server.TrimEnd('/') + "/") }, Options.Create(options));

    private static ScreepsOptions TokenOptions(string server = "http://private.example/") =>
        new() { Server = server, Token = "tok" };

    [Fact]
    public async Task Request_SendsTokenInBothHeaders()
    {
        var handler = new StubHandler(_ => StubHandler.Json("""{"ok":1}"""));
        var client = CreateClient(handler, TokenOptions());

        await client.GetJsonAsync("api/auth/me", TestContext.Current.CancellationToken);

        Assert.Equal("tok", handler.Requests[0].Headers["X-Token"]);
        Assert.Equal("tok", handler.Requests[0].Headers["X-Username"]);
    }

    [Fact]
    public async Task Request_UsesTokenRefreshedByTheServer()
    {
        var first = true;
        var handler = new StubHandler(_ =>
        {
            var response = StubHandler.Json("""{"ok":1}""");
            if (first) response.Headers.Add("X-Token", "fresh");
            first = false;
            return response;
        });
        var client = CreateClient(handler, TokenOptions());

        await client.GetJsonAsync("api/a", TestContext.Current.CancellationToken);
        await client.GetJsonAsync("api/b", TestContext.Current.CancellationToken);

        Assert.Equal("tok", handler.Requests[0].Headers["X-Token"]);
        Assert.Equal("fresh", handler.Requests[1].Headers["X-Token"]);
    }

    [Fact]
    public async Task EndpointRateLimit_ThrowsWithoutRetryAndReportsResetTime()
    {
        var reset = DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 120;
        var handler = new StubHandler(_ =>
        {
            var response = StubHandler.Json("""{"error":"limit"}""", HttpStatusCode.TooManyRequests);
            response.Headers.Add("X-RateLimit-Reset", reset.ToString());
            return response;
        });
        var client = CreateClient(handler, TokenOptions());

        var error = await Assert.ThrowsAsync<McpException>(() => client.GetJsonAsync("api/user/memory", TestContext.Current.CancellationToken));

        Assert.Contains("Rate limit exceeded for GET api/user/memory", error.Message);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task GlobalRateLimit_IsRetriedAndThenSucceeds()
    {
        var attempts = 0;
        var handler = new StubHandler(_ => ++attempts == 1
            ? StubHandler.Json("{}", HttpStatusCode.TooManyRequests)
            : StubHandler.Json("""{"ok":1}"""));
        var client = CreateClient(handler, TokenOptions());

        var body = await client.GetJsonAsync("api/auth/me", TestContext.Current.CancellationToken);

        Assert.Equal(2, handler.Requests.Count);
        Assert.Equal("1", body?["ok"]?.ToString());
    }

    [Fact]
    public async Task NonSuccessStatus_ThrowsWithStatusAndApiBody()
    {
        var handler = new StubHandler(_ => StubHandler.Json("""{"error":"invalid shard"}""", HttpStatusCode.BadRequest));
        var client = CreateClient(handler, TokenOptions());

        var error = await Assert.ThrowsAsync<McpException>(() => client.GetJsonAsync("api/game/time", TestContext.Current.CancellationToken));

        Assert.Contains("400", error.Message);
        Assert.Contains("invalid shard", error.Message);
    }

    [Fact]
    public async Task NoCredentials_ThrowsAndSendsNothing()
    {
        var handler = new StubHandler(_ => StubHandler.Json("{}"));
        var client = CreateClient(handler, new ScreepsOptions { Server = "http://private.example/" });

        var error = await Assert.ThrowsAsync<McpException>(() => client.GetJsonAsync("api/auth/me", TestContext.Current.CancellationToken));

        Assert.Contains("No authentication provided", error.Message);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task EmailAndPassword_OnOfficialServer_ExplainsThatATokenIsRequired()
    {
        var handler = new StubHandler(_ => StubHandler.Json("{}"));
        var client = CreateClient(handler, new ScreepsOptions { Server = "https://screeps.com", Email = "a@b.c", Password = "pw" });

        var error = await Assert.ThrowsAsync<McpException>(() => client.GetJsonAsync("api/auth/me", TestContext.Current.CancellationToken));

        Assert.Contains("SCREEPS_TOKEN", error.Message);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task EmailAndPassword_OnPrivateServer_SignsInOnceAndReusesTheToken()
    {
        var handler = new StubHandler(request => request.Uri.AbsolutePath == "/api/auth/signin"
            ? StubHandler.Json("""{"ok":1,"token":"signed-in"}""")
            : StubHandler.Json("""{"ok":1}"""));
        var client = CreateClient(handler, new ScreepsOptions { Server = "http://private.example/", Email = "a@b.c", Password = "pw" });

        await client.GetJsonAsync("api/auth/me", TestContext.Current.CancellationToken);
        await client.GetJsonAsync("api/user/branches", TestContext.Current.CancellationToken);

        Assert.Equal(3, handler.Requests.Count);
        Assert.Equal("/api/auth/signin", handler.Requests[0].Uri.AbsolutePath);
        Assert.All(handler.Requests.Skip(1), r => Assert.Equal("signed-in", r.Headers["X-Token"]));
    }
}
