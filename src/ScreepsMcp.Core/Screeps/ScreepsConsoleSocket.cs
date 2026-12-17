using System.Net.WebSockets;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;

namespace tvardero.ScreepsMcp.Screeps;

/// <summary>
/// Background WebSocket connection feeding <see cref="ConsoleBuffer"/> (replaces websocket-manager.js / screeps-api).
/// Protocol verified against screepers/node-screeps-api (ScreepsSocketClient.ts): wss://host/socket/websocket,
/// `auth &lt;token&gt;` -> `auth ok &lt;token&gt;`, `subscribe user:&lt;id&gt;/console` and `/cpu`, JSON array frames, optional `gz:` zlib frames.
/// Not yet run against a live server.
/// </summary>
public sealed class ScreepsConsoleSocket : BackgroundService
{
    private readonly ScreepsApiClient api;
    private readonly ConsoleBuffer buffer;
    private readonly IOptions<ScreepsOptions> options;
    private readonly ILogger<ScreepsConsoleSocket> logger;

    /// <summary>Creates the background service.</summary>
    public ScreepsConsoleSocket(
        ScreepsApiClient api,
        ConsoleBuffer buffer,
        IOptions<ScreepsOptions> options,
        ILogger<ScreepsConsoleSocket> logger)
    {
        this.api = api;
        this.buffer = buffer;
        this.options = options;
        this.logger = logger;
    }

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var o = options.Value;
        if (!api.HasCredentials)
        {
            logger.LogWarning("No credentials provided - WebSocket disabled; console logs will not be available");
            return;
        }

        var delay = TimeSpan.FromSeconds(2);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunOnceAsync(o, stoppingToken);
                delay = TimeSpan.FromSeconds(2);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                buffer.Status = "error";
                logger.LogWarning(ex, "Screeps WebSocket failed; retrying in {Delay}", delay);
            }
            buffer.Status = "disconnected";
            try { await Task.Delay(delay, stoppingToken); } catch (OperationCanceledException) { break; }
            delay = TimeSpan.FromSeconds(Math.Min(delay.TotalSeconds * 2, 60));
        }
    }

    private async Task RunOnceAsync(ScreepsOptions o, CancellationToken ct)
    {
        var (status, me) = await api.GetAsync("api/auth/me", ct);
        ScreepsApiClient.EnsureSuccess(status, me);
        var userId = me?["_id"]?.GetValue<string>() ?? throw new InvalidOperationException("Could not determine user id");

        var server = new Uri(o.Server);
        var wsUri = new UriBuilder(server) { Scheme = server.Scheme == "https" ? "wss" : "ws", Path = "/socket/websocket" }.Uri;

        using var ws = new ClientWebSocket();
        await ws.ConnectAsync(wsUri, ct);
        await SendAsync(ws, $"auth {api.CurrentToken}", ct);

        var subscribed = false;
        while (ws.State == WebSocketState.Open && !ct.IsCancellationRequested)
        {
            var msg = await ReceiveAsync(ws, ct);
            if (msg is null) break;

            if (msg.StartsWith("auth ok", StringComparison.Ordinal) && !subscribed)
            {
                await SendAsync(ws, $"subscribe user:{userId}/console", ct);
                await SendAsync(ws, $"subscribe user:{userId}/cpu", ct);
                subscribed = true;
                buffer.Status = "connected";
                logger.LogInformation("WebSocket connected to Screeps");
            }
            else if (msg.StartsWith("auth failed", StringComparison.Ordinal))
            {
                throw new InvalidOperationException("Screeps WebSocket authentication failed");
            }
            else if (msg.StartsWith('[') || msg.StartsWith("gz:", StringComparison.Ordinal))
            {
                HandleFrame(msg);
            }
        }
    }

    private void HandleFrame(string frame)
    {
        try
        {
            if (frame.StartsWith("gz:", StringComparison.Ordinal))
            {
                using var z = new System.IO.Compression.ZLibStream(
                    new MemoryStream(Convert.FromBase64String(frame[3..])), System.IO.Compression.CompressionMode.Decompress);
                using var rd = new StreamReader(z, Encoding.UTF8);
                frame = rd.ReadToEnd();
            }
            if (JsonNode.Parse(frame) is not JsonArray { Count: >= 2 } arr) return;
            if (arr[0]?.GetValue<string>() is not { } channel) return;
            var data = arr[1];
            if (channel.EndsWith("/console", StringComparison.Ordinal))
            {
                var messages = data?["messages"];
                buffer.Add(
                    messages?["log"] is JsonArray l ? l : [],
                    messages?["results"] is JsonArray r ? r : []);
                if (data?["error"]?.ToString() is { Length: > 0 } error) buffer.AddError(error);
            }
            else if (channel.EndsWith("/cpu", StringComparison.Ordinal)
                && data?["cpu"] is JsonValue cpu && data["memory"] is JsonValue memory)
            {
                buffer.SetCpu(cpu.GetValue<double>(), memory.GetValue<double>());
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Error processing console message");
        }
    }

    private static Task SendAsync(ClientWebSocket ws, string text, CancellationToken ct) =>
        ws.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, true, ct);

    private static async Task<string?> ReceiveAsync(ClientWebSocket ws, CancellationToken ct)
    {
        var buf = new byte[16 * 1024];
        using var ms = new MemoryStream();
        WebSocketReceiveResult r;
        do
        {
            r = await ws.ReceiveAsync(buf, ct);
            if (r.MessageType == WebSocketMessageType.Close) return null;
            ms.Write(buf, 0, r.Count);
        } while (!r.EndOfMessage);
        return Encoding.UTF8.GetString(ms.GetBuffer(), 0, (int)ms.Length);
    }
}
