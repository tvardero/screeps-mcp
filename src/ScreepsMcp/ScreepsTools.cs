using System.ComponentModel;
using System.Text.Json;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using ScreepsMcp.Screeps;

namespace ScreepsMcp;

/// <summary>MCP tools; names and parameters match the original server (snake_case tool names, camelCase params).</summary>
[McpServerToolType]
public sealed class ScreepsTools
{
    private readonly ScreepsService screeps;

    public ScreepsTools(ScreepsService screeps)
    {
        this.screeps = screeps;
    }

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private static string Ser(object o) => JsonSerializer.Serialize(o, Json);

    /// <summary>
    /// The SDK returns a generic "An error occurred invoking ..." for non-McpException failures, so the real
    /// message (for example "No authentication provided") is surfaced by rethrowing as McpException.
    /// </summary>
    private static async Task<string> Run(Func<Task<object>> body)
    {
        try { return Ser(await body()); }
        catch (Exception ex) when (ex is not OperationCanceledException and not McpException)
        {
            throw new McpException(ex.Message, ex);
        }
    }

    [McpServerTool(Name = "upload_code"), Description("Upload code to Screeps server. Uploads main.js to the specified branch.")]
    public Task<string> UploadCode(
        [Description("Path to main.js file to upload")] string mainJsPath,
        [Description("Branch name (default: 'default')")] string? branch = null,
        CancellationToken ct = default) => Run(() => screeps.UploadCodeAsync(mainJsPath, branch, ct));

    [McpServerTool(Name = "get_console"), Description("Get recent console logs from Screeps. Useful for monitoring bot output and debugging.")]
    public Task<string> GetConsole(
        [Description("Clear the console buffer before returning (gets only new logs)")] bool clearBuffer = false,
        CancellationToken ct = default) => Run(() => screeps.GetConsoleAsync(clearBuffer, ct));

    [McpServerTool(Name = "execute_command"), Description("Execute a JavaScript command in the Screeps console. Returns the result of the command.")]
    public Task<string> ExecuteCommand(
        [Description("JavaScript command to execute (e.g., 'Game.time' or 'Object.keys(Game.creeps)')")] string command,
        CancellationToken ct = default) => Run(async () => await screeps.ExecuteCommandAsync(command, ct));

    [McpServerTool(Name = "get_memory"), Description("Get bot memory from Screeps. Optionally specify a path to get specific memory section.")]
    public Task<string> GetMemory(
        [Description("Memory path (e.g., 'rooms.W1N1' or leave empty for full memory)")] string path = "",
        CancellationToken ct = default) => Run(() => screeps.GetMemoryAsync(path, ct));

    [McpServerTool(Name = "set_memory"), Description("Set bot memory in Screeps. Useful for configuring bot behavior.")]
    public Task<string> SetMemory(
        [Description("Memory path (e.g., 'config.debug')")] string path,
        [Description("JSON value to set (will be parsed)")] string value,
        CancellationToken ct = default) => Run(() => screeps.SetMemoryAsync(path, value, ct));

    [McpServerTool(Name = "get_room_terrain"), Description("Get terrain data for a room. Returns wall, plain, and swamp positions.")]
    public Task<string> GetRoomTerrain(
        [Description("Room name (e.g., 'W1N1')")] string roomName,
        [Description("Return encoded terrain data (more compact)")] bool encoded = false,
        [Description("Shard name (e.g., 'shard0', 'shard1', 'shard2')")] string shard = "shard0",
        CancellationToken ct = default) => Run(async () => (await screeps.GetRoomTerrainAsync(roomName, encoded, shard, ct))!);

    [McpServerTool(Name = "get_room_status"), Description("Get status information for a room (ownership, reservation, etc).")]
    public Task<string> GetRoomStatus(
        [Description("Room name (e.g., 'W1N1')")] string roomName,
        [Description("Shard name (e.g., 'shard0', 'shard1', 'shard2')")] string shard = "shard0",
        CancellationToken ct = default) => Run(async () => (await screeps.GetRoomStatusAsync(roomName, shard, ct))!);

    [McpServerTool(Name = "get_user_info"), Description("Get current user information (username, GCL, CPU, etc).")]
    public Task<string> GetUserInfo(CancellationToken ct = default) => Run(() => screeps.GetUserInfoAsync(ct));

    [McpServerTool(Name = "get_game_time"), Description("Get current game time/tick for a specific shard. Requires shard parameter (e.g., 'shard0', 'shard1', 'shard2').")]
    public Task<string> GetGameTime(
        [Description("Shard name (default: 'shard0')")] string shard = "shard0",
        CancellationToken ct = default) => Run(() => screeps.GetGameTimeAsync(shard, ct));

    [McpServerTool(Name = "analyze_performance"), Description("Analyze bot performance including CPU usage, bucket level, GCL, room count, and creep count.")]
    public Task<string> AnalyzePerformance(CancellationToken ct = default) => Run(async () => await screeps.AnalyzePerformanceAsync(ct));

    [McpServerTool(Name = "check_for_errors"), Description("Check console logs for errors, exceptions, or undefined references. Returns error details if found.")]
    public Task<string> CheckForErrors(CancellationToken ct = default) => Run(async () => await screeps.CheckForErrorsAsync(ct));

    [McpServerTool(Name = "troubleshoot_bot"), Description("Comprehensive bot health check. Analyzes performance, checks for errors, examines memory, and provides recommendations.")]
    public Task<string> TroubleshootBot(CancellationToken ct = default) => Run(() => screeps.TroubleshootBotAsync(ct));

    [McpServerTool(Name = "get_room_objects"), Description("Get information about objects in a room (structures, creeps, hostiles, energy, controller status).")]
    public Task<string> GetRoomObjects(
        [Description("Room name (e.g., 'W1N1')")] string roomName,
        CancellationToken ct = default) => Run(async () => await screeps.GetRoomObjectsAsync(roomName, ct));
}
