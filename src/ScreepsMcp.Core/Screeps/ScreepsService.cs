using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using ModelContextProtocol;

namespace tvardero.ScreepsMcp.Screeps;

/// <summary>Screeps operations exposed as MCP tools (and REST endpoints on the HTTP branch).</summary>
public sealed class ScreepsService
{
    private static readonly Regex RoomNamePattern = new(@"^[WE]\d+[NS]\d+$", RegexOptions.Compiled);
    private static readonly int[] StatIntervals = [8, 180, 1440];

    private readonly ScreepsApiClient api;
    private readonly ConsoleBuffer buffer;

    /// <summary>Creates the service.</summary>
    public ScreepsService(ScreepsApiClient api, ConsoleBuffer buffer)
    {
        this.api = api;
        this.buffer = buffer;
    }

    private ScreepsOptions Options => api.Options;

    private string ShardOrDefault(string? shard) => Uri.EscapeDataString(string.IsNullOrEmpty(shard) ? Options.Shard : shard);

    private static void ValidateRoomName(string room)
    {
        if (!RoomNamePattern.IsMatch(room))
            throw new McpException($"Invalid room name '{room}'. Expected a name like 'W1N1'.");
    }

    private static void ValidateInterval(int interval)
    {
        if (!StatIntervals.Contains(interval))
            throw new McpException("interval must be 8 (hour), 180 (day) or 1440 (week).");
    }

    // ---- Code ----

    /// <summary>Uploads one file as module "main", or every .js/.wasm file of a directory (module name = relative path without extension).</summary>
    public async Task<object> UploadCodeAsync(string? mainJsPath, string? directory, string? branch, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(mainJsPath) == string.IsNullOrEmpty(directory))
            throw new McpException("Provide exactly one of mainJsPath or directory.");

        var modules = new Dictionary<string, object>();
        if (!string.IsNullOrEmpty(mainJsPath))
        {
            if (!File.Exists(mainJsPath))
                throw new McpException($"File not found: {mainJsPath}");
            modules["main"] = await File.ReadAllTextAsync(mainJsPath, ct);
        }
        else
        {
            if (!Directory.Exists(directory))
                throw new McpException($"Directory not found: {directory}");
            var files = Directory.EnumerateFiles(directory!, "*.*", SearchOption.AllDirectories)
                .Where(f => f.EndsWith(".js", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".wasm", StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (files.Count == 0)
                throw new McpException($"No .js or .wasm files found in {directory}");
            foreach (var file in files)
            {
                var name = Path.ChangeExtension(Path.GetRelativePath(directory!, file), null).Replace('\\', '/');
                modules[name] = file.EndsWith(".wasm", StringComparison.OrdinalIgnoreCase)
                    ? new { binary = Convert.ToBase64String(await File.ReadAllBytesAsync(file, ct)) }
                    : await File.ReadAllTextAsync(file, ct);
            }
        }

        var body = await api.PostJsonAsync("api/user/code",
            new { branch = string.IsNullOrEmpty(branch) ? Options.Branch : branch, modules }, ct);
        var ok = body?["ok"]?.ToString() is "1" or "true" or "True";
        return new
        {
            success = ok,
            message = ok ? "Code uploaded successfully" : "Upload failed",
            modules = modules.Keys.ToList(),
            data = body
        };
    }

    // ---- Console ----

    /// <summary>Returns buffered console logs and results, optionally clearing the buffer.</summary>
    public object GetConsole(bool clearBuffer = false)
    {
        if (!buffer.Connected)
            return new
            {
                logs = Array.Empty<object>(),
                results = Array.Empty<object>(),
                error = "Console logs not available. WebSocket not connected.",
                available = false,
                note = "Console logs are only available over the WebSocket (requires SCREEPS_TOKEN or sign-in)."
            };

        if (clearBuffer) buffer.Clear();
        var (logs, results) = buffer.Snapshot();
        return new
        {
            logs,
            results,
            count = logs.Length,
            errors = buffer.Errors(),
            available = true,
            connectionStatus = buffer.Status
        };
    }

    /// <summary>Outcome of a console command.</summary>
    /// <param name="Success">Whether the command was accepted.</param>
    /// <param name="Command">The command that was sent.</param>
    /// <param name="Error">Error message, if any.</param>
    /// <param name="Note">Extra information, for example when no result arrived in time.</param>
    /// <param name="Results">Results received over the console socket.</param>
    public sealed record ExecResult(bool Success, string Command, string? Error, string? Note, IReadOnlyList<JsonNode?> Results);

    /// <summary>Sends an expression to the console. The result arrives over the WebSocket on the next tick; waits up to waitSeconds for it.</summary>
    public async Task<ExecResult> ExecuteCommandAsync(string command, string? shard = null, int waitSeconds = 5, CancellationToken ct = default)
    {
        var version = buffer.ResultsVersion;
        var (status, body) = await api.PostAsync("api/user/console",
            new { expression = command, shard = string.IsNullOrEmpty(shard) ? Options.Shard : shard }, ct);
        if (status == HttpStatusCode.NotFound)
            return new ExecResult(false, command,
                "Console command endpoint not available. Your bot may need to be active in-game.", null, []);
        ScreepsApiClient.EnsureSuccess(status, body);

        if (waitSeconds > 0 && buffer.Connected)
        {
            var results = await buffer.WaitForResultsAsync(version, TimeSpan.FromSeconds(waitSeconds), ct);
            if (results.Length > 0)
                return new ExecResult(true, command, null, "Command executed.", results);
        }
        return new ExecResult(true, command, null,
            buffer.Connected
                ? "Command sent; no result arrived in time. Use get_console to retrieve it later."
                : "Command sent. The result is only readable over the WebSocket, which is not connected.",
            []);
    }

    // ---- Memory ----

    /// <summary>Reads memory at a path, decoding gzip payloads.</summary>
    public async Task<object> GetMemoryAsync(string path = "", string? shard = null, CancellationToken ct = default)
    {
        var url = $"api/user/memory?shard={ShardOrDefault(shard)}" + (path.Length > 0 ? $"&path={Uri.EscapeDataString(path)}" : "");
        var body = await api.GetJsonAsync(url, ct);
        return new { data = DecodeMemory(body?["data"]), tick = body?["tick"] };
    }

    /// <summary>Memory comes back as a JSON string, or "gz:&lt;base64 zlib&gt;" (zlib/inflate, per node-screeps-api).</summary>
    private static JsonNode? DecodeMemory(JsonNode? data)
    {
        if (data is null) return null;
        if (data is not JsonValue v || !v.TryGetValue<string>(out var s)) return data.DeepClone();
        if (s.StartsWith("gz:", StringComparison.Ordinal))
        {
            using var z = new ZLibStream(new MemoryStream(Convert.FromBase64String(s[3..])), CompressionMode.Decompress);
            using var reader = new StreamReader(z, Encoding.UTF8);
            s = reader.ReadToEnd();
        }
        return JsonNode.Parse(s);
    }

    /// <summary>Writes a JSON value to a memory path.</summary>
    public async Task<object> SetMemoryAsync(string path, string jsonValue, string? shard = null, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(path))
            throw new McpException("path is required (an empty path would overwrite all of Memory)");
        JsonNode? value;
        try { value = JsonNode.Parse(jsonValue); }
        catch (JsonException ex) { throw new McpException($"value is not valid JSON: {ex.Message}"); }
        var body = await api.PostJsonAsync("api/user/memory",
            new { path, value, shard = string.IsNullOrEmpty(shard) ? Options.Shard : shard }, ct);
        return new { success = true, result = body };
    }

    /// <summary>Reads a memory segment (0-99).</summary>
    public async Task<object> GetMemorySegmentAsync(int segment, string? shard = null, CancellationToken ct = default)
    {
        ValidateSegment(segment);
        var body = await api.GetJsonAsync($"api/user/memory-segment?segment={segment}&shard={ShardOrDefault(shard)}", ct);
        return new { segment, data = body?["data"] };
    }

    /// <summary>Writes a memory segment (0-99).</summary>
    public async Task<object> SetMemorySegmentAsync(int segment, string data, string? shard = null, CancellationToken ct = default)
    {
        ValidateSegment(segment);
        var body = await api.PostJsonAsync("api/user/memory-segment",
            new { segment, data, shard = string.IsNullOrEmpty(shard) ? Options.Shard : shard }, ct);
        return new { success = true, result = body };
    }

    private static void ValidateSegment(int segment)
    {
        if (segment is < 0 or > 99) throw new McpException("segment must be between 0 and 99.");
    }

    // ---- Branches ----

    /// <summary>Lists code branches.</summary>
    public async Task<JsonNode?> ListBranchesAsync(CancellationToken ct = default) =>
        await api.GetJsonAsync("api/user/branches", ct);

    /// <summary>Makes a branch the active world or simulation branch.</summary>
    public async Task<JsonNode?> SetActiveBranchAsync(string branch, string activeName = "activeWorld", CancellationToken ct = default)
    {
        if (activeName is not ("activeWorld" or "activeSim"))
            throw new McpException("activeName must be 'activeWorld' or 'activeSim'.");
        return await api.PostJsonAsync("api/user/set-active-branch", new { branch, activeName }, ct);
    }

    /// <summary>Clones a branch under a new name.</summary>
    public async Task<JsonNode?> CloneBranchAsync(string branch, string newName, CancellationToken ct = default) =>
        await api.PostJsonAsync("api/user/clone-branch", new { branch, newName }, ct);

    /// <summary>Deletes a branch.</summary>
    public async Task<JsonNode?> DeleteBranchAsync(string branch, CancellationToken ct = default) =>
        await api.PostJsonAsync("api/user/delete-branch", new { branch }, ct);

    // ---- Rooms and world ----

    /// <summary>Gets room terrain, optionally encoded.</summary>
    public async Task<JsonNode?> GetRoomTerrainAsync(string room, bool encoded = false, string? shard = null, CancellationToken ct = default)
    {
        ValidateRoomName(room);
        return await api.GetJsonAsync(
            $"api/game/room-terrain?room={Uri.EscapeDataString(room)}&shard={ShardOrDefault(shard)}{(encoded ? "&encoded=1" : "")}", ct);
    }

    /// <summary>Gets room status.</summary>
    public async Task<JsonNode?> GetRoomStatusAsync(string room, string? shard = null, CancellationToken ct = default)
    {
        ValidateRoomName(room);
        return await api.GetJsonAsync($"api/game/room-status?room={Uri.EscapeDataString(room)}&shard={ShardOrDefault(shard)}", ct);
    }

    /// <summary>Real room objects from the API (works without a running bot).</summary>
    public async Task<JsonNode?> GetRoomObjectsAsync(string room, string? shard = null, CancellationToken ct = default)
    {
        ValidateRoomName(room);
        return await api.GetJsonAsync($"api/game/room-objects?room={Uri.EscapeDataString(room)}&shard={ShardOrDefault(shard)}", ct);
    }

    /// <summary>Gets a room overview for a stats interval (8, 180 or 1440).</summary>
    public async Task<JsonNode?> GetRoomOverviewAsync(string room, int interval = 8, string? shard = null, CancellationToken ct = default)
    {
        ValidateRoomName(room);
        ValidateInterval(interval);
        return await api.GetJsonAsync(
            $"api/game/room-overview?room={Uri.EscapeDataString(room)}&interval={interval}&shard={ShardOrDefault(shard)}", ct);
    }

    /// <summary>Gets map statistics for a set of rooms.</summary>
    public async Task<JsonNode?> GetMapStatsAsync(string[] rooms, string statName = "owner0", string? shard = null, CancellationToken ct = default)
    {
        if (rooms.Length == 0) throw new McpException("rooms must contain at least one room name.");
        foreach (var room in rooms) ValidateRoomName(room);
        return await api.PostJsonAsync("api/game/map-stats",
            new { rooms, statName, shard = string.IsNullOrEmpty(shard) ? Options.Shard : shard }, ct);
    }

    /// <summary>Gets the world size.</summary>
    public async Task<JsonNode?> GetWorldSizeAsync(string? shard = null, CancellationToken ct = default) =>
        await api.GetJsonAsync($"api/game/world-size?shard={ShardOrDefault(shard)}", ct);

    /// <summary>Gets shard information.</summary>
    public async Task<JsonNode?> GetShardsInfoAsync(CancellationToken ct = default) =>
        await api.GetJsonAsync("api/game/shards/info", ct);

    /// <summary>Gets the current game tick of a shard.</summary>
    public async Task<object> GetGameTimeAsync(string? shard = null, CancellationToken ct = default)
    {
        var (status, body) = await api.GetAsync($"api/game/time?shard={ShardOrDefault(shard)}", ct);
        if (body?["error"]?.ToString() == "invalid shard")
            throw new McpException("Game time requires a valid shard name, for example \"shard0\", \"shard1\" or \"shard2\".");
        ScreepsApiClient.EnsureSuccess(status, body);
        return new { time = body?["time"], shard = string.IsNullOrEmpty(shard) ? Options.Shard : shard };
    }

    // ---- User ----

    /// <summary>Gets profile information of the authenticated user.</summary>
    public async Task<object> GetUserInfoAsync(CancellationToken ct = default)
    {
        var d = await api.GetJsonAsync("api/auth/me", ct) ?? new JsonObject();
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

    /// <summary>Gets the user overview for a stats interval.</summary>
    public async Task<JsonNode?> GetUserOverviewAsync(int interval = 8, string statName = "energyControl", CancellationToken ct = default)
    {
        ValidateInterval(interval);
        return await api.GetJsonAsync($"api/user/overview?interval={interval}&statName={Uri.EscapeDataString(statName)}", ct);
    }

    /// <summary>Gets user statistics for a stats interval.</summary>
    public async Task<JsonNode?> GetUserStatsAsync(int interval = 8, CancellationToken ct = default)
    {
        ValidateInterval(interval);
        var me = await api.GetJsonAsync("api/auth/me", ct);
        var id = me?["_id"]?.ToString() ?? throw new McpException("Could not determine user id.");
        return await api.GetJsonAsync($"api/user/stats?id={Uri.EscapeDataString(id)}&interval={interval}", ct);
    }

    /// <summary>Shows what the configured token is allowed to do (permissions and rate limits).</summary>
    public async Task<JsonNode?> GetTokenInfoAsync(CancellationToken ct = default)
    {
        var token = api.CurrentToken ?? throw new McpException("No token available. Set SCREEPS_TOKEN.");
        return await api.GetJsonAsync($"api/auth/query-token?token={Uri.EscapeDataString(token)}", ct);
    }

    // ---- Diagnostics ----

    /// <summary>Result of a performance analysis.</summary>
    /// <param name="Command">The console command that was run.</param>
    /// <param name="Data">Parsed command output.</param>
    /// <param name="LastTick">Latest CPU sample, if any.</param>
    public sealed record PerformanceResult(ExecResult Command, JsonNode? Data, object? LastTick);

    /// <summary>Collects CPU and memory figures from the game and the latest CPU sample.</summary>
    public async Task<PerformanceResult> AnalyzePerformanceAsync(CancellationToken ct = default)
    {
        var exec = await ExecuteCommandAsync("""
            JSON.stringify({
              cpu: { bucket: Game.cpu.bucket, limit: Game.cpu.limit, tickLimit: Game.cpu.tickLimit, used: Game.cpu.getUsed() },
              gcl: { level: Game.gcl.level, progress: Game.gcl.progress, progressTotal: Game.gcl.progressTotal },
              rooms: Object.keys(Game.rooms).length,
              creeps: Object.keys(Game.creeps).length,
              time: Game.time
            })
            """, null, 5, ct);

        JsonNode? data = null;
        try
        {
            if (exec.Results.Count > 0 && exec.Results[0]?.ToString() is { } raw)
                data = JsonNode.Parse(raw);
        }
        catch (JsonException) { /* leave data null; the raw result is still returned */ }

        var cpu = buffer.LastCpu;
        return new PerformanceResult(exec, data,
            cpu is null ? null : new { cpuUsed = cpu.Cpu, memoryBytes = cpu.Memory, receivedAtUtc = cpu.ReceivedAtUtc });
    }

    /// <summary>Result of scanning console output for errors.</summary>
    /// <param name="HasErrors">Whether any error was found.</param>
    /// <param name="ErrorCount">Number of errors found.</param>
    /// <param name="Errors">The matching log entries.</param>
    /// <param name="AllLogs">All buffered log entries.</param>
    /// <param name="Note">Extra information, for example when the socket is not connected.</param>
    public sealed record ErrorCheck(bool HasErrors, int ErrorCount, IReadOnlyList<JsonNode?> Errors, IReadOnlyList<JsonNode?> AllLogs, string? Note);

    /// <summary>Scans buffered console output for errors and exceptions.</summary>
    public ErrorCheck CheckForErrors()
    {
        if (!buffer.Connected)
            return new ErrorCheck(false, 0, [], [],
                "Console logs not available (WebSocket not connected), so errors cannot be checked.");

        var (logs, _) = buffer.Snapshot();
        var errors = logs
            .Where(l =>
            {
                var text = (l is JsonValue v && v.TryGetValue<string>(out var s) ? s : l?.ToJsonString() ?? "").ToLowerInvariant();
                return text.Contains("error") || text.Contains("exception");
            })
            .Concat(buffer.Errors().Select(e => (JsonNode?)JsonValue.Create(e)))
            .ToList();
        return new ErrorCheck(errors.Count > 0, errors.Count, errors, logs, null);
    }

    /// <summary>Runs diagnostics and returns plain-text recommendations.</summary>
    public async Task<object> TroubleshootBotAsync(CancellationToken ct = default)
    {
        var performanceTask = AnalyzePerformanceAsync(ct);
        var memoryTask = GetMemoryAsync("", null, ct);
        var userTask = GetUserInfoAsync(ct);
        await Task.WhenAll(performanceTask, memoryTask, userTask);

        var performance = performanceTask.Result;
        var errors = CheckForErrors();
        return new
        {
            timestamp = DateTime.UtcNow.ToString("O"),
            user = userTask.Result,
            performance,
            errors,
            memorySize = JsonSerializer.Serialize(memoryTask.Result).Length,
            recommendations = Recommend(performance, errors)
        };
    }

    private static List<string> Recommend(PerformanceResult performance, ErrorCheck errors)
    {
        var recommendations = new List<string>();
        var data = performance.Data;
        if (data is null)
        {
            recommendations.Add("Unable to read performance data (the bot may not be running, or the WebSocket is not connected).");
        }
        else
        {
            var bucket = data["cpu"]?["bucket"]?.GetValue<double>();
            if (bucket < 1000) recommendations.Add("WARNING: CPU bucket is low. Consider optimizing your code or reducing operations.");
            if (bucket < 100) recommendations.Add("CRITICAL: CPU bucket critically low! Bot may stop functioning.");
            if (data["creeps"]?.GetValue<double>() == 0) recommendations.Add("WARNING: No creeps found. Check spawn logic.");
        }
        if (errors.HasErrors)
            recommendations.Add($"Found {errors.ErrorCount} error(s) in console logs. Check error details.");
        if (recommendations.Count == 0)
            recommendations.Add("Bot appears healthy.");
        return recommendations;
    }
}
