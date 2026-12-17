using System.Collections.Concurrent;
using System.IO.Compression;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace tvardero.ScreepsMcp.Tests.Infrastructure;

public sealed record RecordedRequest(string Method, string Path, string Query, string Body, string? Token);

/// <summary>A small in-process Screeps server (HTTP API and console WebSocket) used by the integration tests.</summary>
public sealed class FakeScreepsServer : IAsyncDisposable
{
    public const string UserId = "u1";
    public const string Token = "test-token";

    private readonly ConcurrentQueue<RecordedRequest> requests = new();
    private readonly ConcurrentDictionary<WebSocket, byte> sockets = new();
    private readonly SemaphoreSlim sendLock = new(1, 1);
    private readonly List<string> webSocketAuthTokens = [];
    private WebApplication? app;

    public Uri BaseAddress { get; private set; } = null!;

    public IReadOnlyList<RecordedRequest> Requests => requests.ToArray();

    public IReadOnlyList<string> WebSocketAuthTokens
    {
        get { lock (webSocketAuthTokens) return webSocketAuthTokens.ToArray(); }
    }

    public RecordedRequest? LastRequest(string method, string path) =>
        requests.Where(r => r.Method == method && r.Path == path).LastOrDefault();

    public async Task StartAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        app = builder.Build();
        app.UseWebSockets();

        app.Use(async (context, next) =>
        {
            context.Request.EnableBuffering();
            using var reader = new StreamReader(context.Request.Body, Encoding.UTF8, leaveOpen: true);
            var body = await reader.ReadToEndAsync();
            context.Request.Body.Position = 0;
            requests.Enqueue(new RecordedRequest(
                context.Request.Method, context.Request.Path, context.Request.QueryString.Value ?? "", body,
                context.Request.Headers["X-Token"].FirstOrDefault()));
            await next();
        });

        app.MapGet("/api/auth/me", () => Results.Json(new
        {
            _id = UserId, username = "tester", gcl = 2_500_000, cpu = 20, credits = 5, resources = new { pixel = 3 }
        }));
        app.MapGet("/api/auth/query-token", () => Results.Json(new { ok = 1, token = new { full = true } }));
        app.MapGet("/api/game/room-objects", (string room) =>
            Results.Json(new { ok = 1, objects = new[] { new { type = "source", room } } }));
        app.MapGet("/api/game/room-status", () => Results.Json(new { ok = 1, room = new { status = "normal" } }));
        app.MapGet("/api/game/room-terrain", () => Results.Json(new { ok = 1, terrain = Array.Empty<object>() }));
        app.MapGet("/api/game/time", () => Results.Json(new { ok = 1, time = 12345 }));
        app.MapGet("/api/game/world-size", () => Results.Json(new { ok = 1, width = 10, height = 10 }));
        app.MapGet("/api/game/shards/info", () => Results.Json(new { ok = 1, shards = Array.Empty<object>() }));
        app.MapGet("/api/user/overview", () => Results.Json(new { ok = 1, totals = new { } }));
        app.MapGet("/api/user/stats", () => Results.Json(new { ok = 1, stats = new { } }));
        app.MapGet("/api/user/memory", (string? path) =>
            Results.Json(new { ok = 1, data = path is null ? GzipMemory("""{"creeps":{"a":1}}""") : "42" }));
        app.MapPost("/api/user/memory", () => Results.Json(new { ok = 1 }));
        app.MapGet("/api/user/memory-segment", () => Results.Json(new { ok = 1, data = "segment-data" }));
        app.MapPost("/api/user/memory-segment", () => Results.Json(new { ok = 1 }));
        app.MapPost("/api/user/code", () => Results.Json(new { ok = 1 }));
        // Endpoint-specific rate limit: x-ratelimit-reset is a UTC epoch in seconds.
        app.MapGet("/api/user/branches", (HttpContext c) =>
        {
            c.Response.Headers["X-RateLimit-Reset"] = (DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 60).ToString();
            return Results.Json(new { error = "rate limit exceeded" }, statusCode: StatusCodes.Status429TooManyRequests);
        });
        app.MapPost("/api/user/console", async (HttpContext c) =>
        {
            var expression = JsonNode.Parse(await new StreamReader(c.Request.Body).ReadToEndAsync())?["expression"]?.ToString();
            await BroadcastAsync(ConsoleFrame([$"ran: {expression}"], [$"result:{expression}"]));
            return Results.Json(new { ok = 1 });
        });
        app.Map("/socket/websocket", HandleWebSocketAsync);

        await app.StartAsync();
        BaseAddress = new Uri(app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First());
    }

    private static string ConsoleFrame(string[] log, string[] results) =>
        JsonSerializer.Serialize(new object[] { $"user:{UserId}/console", new { messages = new { log, results } } });

    private static string GzipMemory(string json)
    {
        using var output = new MemoryStream();
        using (var z = new ZLibStream(output, CompressionLevel.Fastest, leaveOpen: true))
            z.Write(Encoding.UTF8.GetBytes(json));
        return "gz:" + Convert.ToBase64String(output.ToArray());
    }

    private async Task HandleWebSocketAsync(HttpContext context)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        using var socket = await context.WebSockets.AcceptWebSocketAsync();
        sockets[socket] = 0;
        var buffer = new byte[4096];
        try
        {
            while (socket.State == WebSocketState.Open)
            {
                var result = await socket.ReceiveAsync(buffer, context.RequestAborted);
                if (result.MessageType == WebSocketMessageType.Close) break;
                var message = Encoding.UTF8.GetString(buffer, 0, result.Count);
                if (message.StartsWith("auth ", StringComparison.Ordinal))
                {
                    lock (webSocketAuthTokens) webSocketAuthTokens.Add(message[5..]);
                    await SendAsync(socket, "auth ok " + message[5..]);
                }
                else if (message == $"subscribe user:{UserId}/console")
                {
                    await SendAsync(socket, ConsoleFrame(["boot line"], []));
                }
                else if (message == $"subscribe user:{UserId}/cpu")
                {
                    await SendAsync(socket, JsonSerializer.Serialize(new object[] { $"user:{UserId}/cpu", new { cpu = 12, memory = 3456 } }));
                }
            }
        }
        catch (Exception ex) when (ex is OperationCanceledException or WebSocketException)
        {
            // client went away
        }
        finally
        {
            sockets.TryRemove(socket, out _);
        }
    }

    private async Task SendAsync(WebSocket socket, string text)
    {
        await sendLock.WaitAsync();
        try
        {
            if (socket.State == WebSocketState.Open)
                await socket.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, true, CancellationToken.None);
        }
        finally { sendLock.Release(); }
    }

    private async Task BroadcastAsync(string text)
    {
        foreach (var socket in sockets.Keys) await SendAsync(socket, text);
    }

    public async ValueTask DisposeAsync()
    {
        if (app is not null) await app.DisposeAsync();
    }
}
