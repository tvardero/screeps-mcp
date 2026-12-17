using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using ModelContextProtocol;

namespace ScreepsMcp.Screeps;

/// <summary>The 13 operations of the original server. Results are plain objects serialized by callers.</summary>
public sealed class ScreepsService
{
    private readonly ScreepsApiClient api;
    private readonly ConsoleBuffer buffer;

    public ScreepsService(ScreepsApiClient api, ConsoleBuffer buffer)
    {
        this.api = api;
        this.buffer = buffer;
    }

    private ScreepsOptions Options => api.Options;

    public async Task<object> UploadCodeAsync(string mainJsPath, string? branch, CancellationToken ct = default)
    {
        if (!File.Exists(mainJsPath))
            throw new McpException($"File not found: {mainJsPath}");
        var content = await File.ReadAllTextAsync(mainJsPath, ct);
        var (status, body) = await api.PostAsync("api/user/code",
            new { branch = string.IsNullOrEmpty(branch) ? Options.Branch : branch, modules = new { main = content } }, ct);
        ScreepsApiClient.EnsureSuccess(status, body);
        var ok = body?["ok"] is not null && body["ok"]!.ToString() is "1" or "true";
        return new
        {
            success = status == HttpStatusCode.OK,
            statusCode = (int)status,
            message = ok ? "Code uploaded successfully" : "Upload failed",
            data = body
        };
    }

    public async Task<object> GetConsoleAsync(bool clearBuffer = false, CancellationToken ct = default)
    {
        if (buffer.Connected)
        {
            if (clearBuffer) buffer.Clear();
            var (logs, results) = buffer.Snapshot();
            return new
            {
                logs, results,
                count = logs.Length,
                error = (string?)null,
                available = true,
                source = "websocket",
                connectionStatus = buffer.Status,
                note = "Real-time console logs via WebSocket"
            };
        }

        // Fallback to HTTP (likely 404, as in the original).
        var (status, body) = await api.GetAsync("api/user/console", ct);
        if (status == HttpStatusCode.NotFound)
            return new
            {
                logs = Array.Empty<object>(), results = Array.Empty<object>(),
                error = "Console logs not available. WebSocket not connected.",
                available = false,
                note = "WebSocket connection needed for console logs. Check server startup logs."
            };
        ScreepsApiClient.EnsureSuccess(status, body);
        return new
        {
            logs = body?["log"] ?? body?["logs"] ?? new JsonArray(),
            results = body?["results"] ?? new JsonArray(),
            error = body?["error"],
            available = true,
            source = "http"
        };
    }

    public async Task<ExecResult> ExecuteCommandAsync(string command, CancellationToken ct = default)
    {
        var (status, body) = await api.PostAsync("api/user/console", new { expression = command, shard = Options.Shard }, ct);
        if (status == HttpStatusCode.NotFound)
            return new ExecResult(false, null, command,
                "Console command endpoint not available. Your bot may need to be active in-game.", null);
        ScreepsApiClient.EnsureSuccess(status, body);
        return new ExecResult(status == HttpStatusCode.OK, body, command, null,
            "Command sent successfully. Results will appear in next game tick. Use get_console to retrieve results.");
    }

    public sealed record ExecResult(bool Success, JsonNode? Result, string Command, string? Error, string? Note);

    public async Task<object> GetMemoryAsync(string path = "", CancellationToken ct = default)
    {
        var url = $"api/user/memory?shard={Uri.EscapeDataString(Options.Shard)}" + (path.Length > 0 ? $"&path={Uri.EscapeDataString(path)}" : "");
        var (status, body) = await api.GetAsync(url, ct);
        ScreepsApiClient.EnsureSuccess(status, body);
        return new { data = DecodeMemory(body?["data"]), tick = body?["tick"] };
    }

    /// <summary>Memory comes back as a JSON string, or "gz:&lt;base64 zlib&gt;" (zlib/inflate, per node-screeps-api).</summary>
    private static JsonNode? DecodeMemory(JsonNode? data)
    {
        if (data is null) return null;
        if (data is not JsonValue v || !v.TryGetValue<string>(out var s)) return data.DeepClone();
        if (s.StartsWith("gz:", StringComparison.Ordinal))
        {
            using var gz = new ZLibStream(new MemoryStream(Convert.FromBase64String(s[3..])), CompressionMode.Decompress);
            using var reader = new StreamReader(gz, Encoding.UTF8);
            s = reader.ReadToEnd();
        }
        return JsonNode.Parse(s);
    }

    public async Task<object> SetMemoryAsync(string path, string jsonValue, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(path))
            throw new McpException("path is required (an empty path would overwrite all of Memory)");
        JsonNode? value;
        try { value = JsonNode.Parse(jsonValue); } // validates, like JSON.parse in the original
        catch (JsonException ex) { throw new McpException($"value is not valid JSON: {ex.Message}"); }
        // The API takes the value as JSON (not a pre-stringified string, as the original sent).
        var (status, body) = await api.PostAsync("api/user/memory", new { path, value, shard = Options.Shard }, ct);
        ScreepsApiClient.EnsureSuccess(status, body);
        return new { success = status == HttpStatusCode.OK, result = body };
    }

    private static readonly Regex RoomNamePattern = new(@"^[WE]\d+[NS]\d+$", RegexOptions.Compiled);

    private static void ValidateRoomName(string room)
    {
        if (!RoomNamePattern.IsMatch(room))
            throw new McpException($"Invalid room name '{room}'. Expected a name like 'W1N1'.");
    }

    public async Task<JsonNode?> GetRoomTerrainAsync(string room, bool encoded = false, string? shard = null, CancellationToken ct = default)
    {
        ValidateRoomName(room);
        var url = $"api/game/room-terrain?room={Uri.EscapeDataString(room)}&shard={Uri.EscapeDataString(shard ?? Options.Shard)}{(encoded ? "&encoded=1" : "")}";
        var (status, body) = await api.GetAsync(url, ct);
        ScreepsApiClient.EnsureSuccess(status, body);
        return body;
    }

    public async Task<JsonNode?> GetRoomStatusAsync(string room, string? shard = null, CancellationToken ct = default)
    {
        ValidateRoomName(room);
        var (status, body) = await api.GetAsync(
            $"api/game/room-status?room={Uri.EscapeDataString(room)}&shard={Uri.EscapeDataString(shard ?? Options.Shard)}", ct);
        ScreepsApiClient.EnsureSuccess(status, body);
        return body;
    }

    public async Task<object> GetUserInfoAsync(CancellationToken ct = default)
    {
        var (status, body) = await api.GetAsync("api/auth/me", ct);
        ScreepsApiClient.EnsureSuccess(status, body);
        var d = body ?? new JsonObject();
        double? gcl = d["gcl"] is JsonValue g && g.TryGetValue<double>(out var gd) ? gd : null;
        return new
        {
            username = d["username"],
            userId = d["_id"],
            gcl = d["gcl"],
            gclLevel = gcl is { } x ? (int)Math.Floor(x / 1_000_000) + 1 : 1,
            cpu = d["cpu"],
            cpuShard = d["cpuShard"],
            credits = d["credits"],
            money = d["money"],
            power = d["power"],
            pixels = d["resources"]?["pixel"] ?? 0,
            badge = d["badge"],
            lastRespawnDate = d["lastRespawnDate"],
            steam = d["steam"] is { } st ? new { id = st["id"], displayName = st["displayName"] } : null,
            github = d["github"] is { } gh ? new { username = gh["username"], repo = gh["repo"]?["name"] } : null,
            raw = d
        };
    }

    public async Task<object> GetGameTimeAsync(string? shard = null, CancellationToken ct = default)
    {
        shard ??= Options.Shard;
        var (status, body) = await api.GetAsync($"api/game/time?shard={Uri.EscapeDataString(shard)}", ct);
        if (body?["error"]?.ToString() == "invalid shard")
            return new
            {
                error = "Game time requires a valid shard name. Try \"shard0\", \"shard1\", or \"shard2\".",
                note = "You may need an active game session to get game time.",
                shard
            };
        ScreepsApiClient.EnsureSuccess(status, body);
        return new { time = body?["time"], tick = body?["time"], shard };
    }

    public Task<ExecResult> GetRoomObjectsAsync(string room, CancellationToken ct = default)
    {
        ValidateRoomName(room);
        var r = JsonSerializer.Serialize(room); // safe JS string literal (original interpolated raw)
        var cmd = $$"""
            JSON.stringify({
              structures: (Game.rooms[{{r}}]?.find(FIND_STRUCTURES) || []).length,
              creeps: (Game.rooms[{{r}}]?.find(FIND_MY_CREEPS) || []).length,
              hostiles: (Game.rooms[{{r}}]?.find(FIND_HOSTILE_CREEPS) || []).length,
              energy: Game.rooms[{{r}}]?.energyAvailable,
              controller: {
                level: Game.rooms[{{r}}]?.controller?.level,
                progress: Game.rooms[{{r}}]?.controller?.progress,
                progressTotal: Game.rooms[{{r}}]?.controller?.progressTotal
              }
            })
            """;
        return ExecuteCommandAsync(cmd, ct);
    }

    public Task<ExecResult> AnalyzePerformanceAsync(CancellationToken ct = default) =>
        ExecuteCommandAsync("""
            JSON.stringify({
              cpu: { bucket: Game.cpu.bucket, limit: Game.cpu.limit, tickLimit: Game.cpu.tickLimit, used: Game.cpu.getUsed() },
              gcl: { level: Game.gcl.level, progress: Game.gcl.progress, progressTotal: Game.gcl.progressTotal },
              rooms: Object.keys(Game.rooms).length,
              creeps: Object.keys(Game.creeps).length,
              time: Game.time
            })
            """, ct);

    public sealed record ErrorCheck(bool HasErrors, int ErrorCount, IReadOnlyList<JsonNode?> Errors, IReadOnlyList<JsonNode?> AllLogs, string? Note);

    public Task<ErrorCheck> CheckForErrorsAsync(CancellationToken ct = default)
    {
        var (logs, _) = buffer.Snapshot();
        if (!buffer.Connected)
            return Task.FromResult(new ErrorCheck(false, 0, [], [],
                "Console logs not available via HTTP API. Bot appears to be functioning normally based on authentication."));
        var errors = logs.Where(l =>
        {
            var t = (l is JsonValue v && v.TryGetValue<string>(out var s) ? s : l?.ToJsonString() ?? "").ToLowerInvariant();
            return t.Contains("error") || t.Contains("exception") || t.Contains("undefined");
        }).ToList();
        return Task.FromResult(new ErrorCheck(errors.Count > 0, errors.Count, errors, logs, null));
    }

    public async Task<object> TroubleshootBotAsync(CancellationToken ct = default)
    {
        try
        {
            var perfT = AnalyzePerformanceAsync(ct);
            var errT = CheckForErrorsAsync(ct);
            var memT = GetMemoryAsync("", ct);
            var userT = GetUserInfoAsync(ct);
            await Task.WhenAll(perfT, errT, memT, userT);
            var perf = perfT.Result;
            var errors = errT.Result;
            var memoryJson = JsonSerializer.Serialize(memT.Result);
            return new
            {
                timestamp = DateTime.UtcNow.ToString("O"),
                user = userT.Result,
                performance = perf.Result,
                errors,
                memorySize = memoryJson.Length, // GUESS: original measured JSON.stringify(memory.data).length
                recommendations = Recommend(perf, errors)
            };
        }
        catch (Exception ex)
        {
            return new { error = ex.Message, troubleshootingFailed = true };
        }
    }

    private static List<string> Recommend(ExecResult perf, ErrorCheck errors)
    {
        var r = new List<string>();
        try
        {
            var raw = perf.Result?["result"]?.ToString() ?? throw new InvalidOperationException();
            var data = JsonNode.Parse(raw)!;
            var bucket = data["cpu"]?["bucket"]?.GetValue<double>();
            if (bucket < 1000) r.Add("WARNING: CPU bucket is low. Consider optimizing your code or reducing operations.");
            if (bucket < 100) r.Add("CRITICAL: CPU bucket critically low! Bot may stop functioning.");
            if (errors.HasErrors) r.Add($"Found {errors.ErrorCount} error(s) in console logs. Check error details.");
            if (data["creeps"]?.GetValue<double>() == 0) r.Add("WARNING: No creeps found. Check spawn logic.");
        }
        catch { r.Add("Unable to parse performance data"); }
        if (r.Count == 0) r.Add("Bot appears healthy.");
        return r;
    }
}
