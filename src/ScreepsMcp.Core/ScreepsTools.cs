using System.ComponentModel;
using System.Text.Json;
using ModelContextProtocol.Server;
using tvardero.ScreepsMcp.Screeps;

namespace tvardero.ScreepsMcp;

/// <summary>
/// MCP tools. Errors the caller can act on are thrown as McpException by the API client and service;
/// anything else surfaces to the client as the SDK's generic tool error.
/// </summary>
[McpServerToolType]
public sealed class ScreepsTools
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private readonly ScreepsService screeps;

    /// <summary>Creates the tool set.</summary>
    public ScreepsTools(ScreepsService screeps)
    {
        this.screeps = screeps;
    }

    private static string Ser(object? o) => JsonSerializer.Serialize(o, Json);

    // ---- Code ----

    /// <summary>Uploads code from a main.js file or a directory.</summary>
    [McpServerTool(Name = "upload_code"), Description("Upload code to a Screeps branch. Give mainJsPath to upload one file as module 'main', or directory to upload every .js and .wasm file in it as modules.")]
    public async Task<string> UploadCode(
        [Description("Path to main.js file to upload")] string? mainJsPath = null,
        [Description("Directory of .js/.wasm modules to upload (module name = relative path without extension)")] string? directory = null,
        [Description("Branch name (default: 'default')")] string? branch = null,
        CancellationToken ct = default) => Ser(await screeps.UploadCodeAsync(mainJsPath, directory, branch, ct));

    /// <summary>Lists code branches.</summary>
    [McpServerTool(Name = "list_branches"), Description("List code branches and which are active (world and simulation).")]
    public async Task<string> ListBranches(CancellationToken ct = default) => Ser(await screeps.ListBranchesAsync(ct));

    /// <summary>Sets the active branch.</summary>
    [McpServerTool(Name = "set_active_branch"), Description("Make a branch the active one for the world or the simulation.")]
    public async Task<string> SetActiveBranch(
        [Description("Branch name")] string branch,
        [Description("'activeWorld' (default) or 'activeSim'")] string activeName = "activeWorld",
        CancellationToken ct = default) => Ser(await screeps.SetActiveBranchAsync(branch, activeName, ct));

    /// <summary>Clones a branch.</summary>
    [McpServerTool(Name = "clone_branch"), Description("Clone a branch under a new name.")]
    public async Task<string> CloneBranch(
        [Description("Source branch name")] string branch,
        [Description("Name of the new branch")] string newName,
        CancellationToken ct = default) => Ser(await screeps.CloneBranchAsync(branch, newName, ct));

    /// <summary>Deletes a branch.</summary>
    [McpServerTool(Name = "delete_branch"), Description("Delete a code branch. This cannot be undone.")]
    public async Task<string> DeleteBranch(
        [Description("Branch name")] string branch,
        CancellationToken ct = default) => Ser(await screeps.DeleteBranchAsync(branch, ct));

    // ---- Console ----

    /// <summary>Returns buffered console output.</summary>
    [McpServerTool(Name = "get_console"), Description("Get recent console logs from Screeps. Useful for monitoring bot output and debugging.")]
    public string GetConsole(
        [Description("Clear the console buffer before returning (gets only new logs)")] bool clearBuffer = false) =>
        Ser(screeps.GetConsole(clearBuffer));

    /// <summary>Runs a console command.</summary>
    [McpServerTool(Name = "execute_command"), Description("Execute a JavaScript command in the Screeps console. The result arrives on the next tick; waits up to waitSeconds for it.")]
    public async Task<string> ExecuteCommand(
        [Description("JavaScript command to execute (e.g., 'Game.time' or 'Object.keys(Game.creeps)')")] string command,
        [Description("Shard name (official servers; default from SCREEPS_SHARD)")] string? shard = null,
        [Description("Seconds to wait for the result (0 returns immediately; default 5)")] int waitSeconds = 5,
        CancellationToken ct = default) => Ser(await screeps.ExecuteCommandAsync(command, shard, waitSeconds, ct));

    // ---- Memory ----

    /// <summary>Reads memory.</summary>
    [McpServerTool(Name = "get_memory"), Description("Get bot memory from Screeps. Optionally specify a path to get specific memory section.")]
    public async Task<string> GetMemory(
        [Description("Memory path (e.g., 'rooms.W1N1' or leave empty for full memory)")] string path = "",
        [Description("Shard name (official servers; default from SCREEPS_SHARD)")] string? shard = null,
        CancellationToken ct = default) => Ser(await screeps.GetMemoryAsync(path, shard, ct));

    /// <summary>Writes memory.</summary>
    [McpServerTool(Name = "set_memory"), Description("Set bot memory in Screeps. Useful for configuring bot behavior.")]
    public async Task<string> SetMemory(
        [Description("Memory path (e.g., 'config.debug')")] string path,
        [Description("JSON value to set (will be parsed)")] string value,
        [Description("Shard name (official servers; default from SCREEPS_SHARD)")] string? shard = null,
        CancellationToken ct = default) => Ser(await screeps.SetMemoryAsync(path, value, shard, ct));

    /// <summary>Reads a memory segment.</summary>
    [McpServerTool(Name = "get_memory_segment"), Description("Read a RawMemory segment (0-99).")]
    public async Task<string> GetMemorySegment(
        [Description("Segment number, 0-99")] int segment,
        [Description("Shard name (official servers; default from SCREEPS_SHARD)")] string? shard = null,
        CancellationToken ct = default) => Ser(await screeps.GetMemorySegmentAsync(segment, shard, ct));

    /// <summary>Writes a memory segment.</summary>
    [McpServerTool(Name = "set_memory_segment"), Description("Write a RawMemory segment (0-99). Replaces the whole segment.")]
    public async Task<string> SetMemorySegment(
        [Description("Segment number, 0-99")] int segment,
        [Description("Segment contents (string)")] string data,
        [Description("Shard name (official servers; default from SCREEPS_SHARD)")] string? shard = null,
        CancellationToken ct = default) => Ser(await screeps.SetMemorySegmentAsync(segment, data, shard, ct));

    // ---- Rooms and world ----

    /// <summary>Gets room terrain.</summary>
    [McpServerTool(Name = "get_room_terrain"), Description("Get terrain data for a room. Returns wall, plain, and swamp positions.")]
    public async Task<string> GetRoomTerrain(
        [Description("Room name (e.g., 'W1N1')")] string roomName,
        [Description("Return encoded terrain data (more compact)")] bool encoded = false,
        [Description("Shard name (official servers; default from SCREEPS_SHARD)")] string? shard = null,
        CancellationToken ct = default) => Ser(await screeps.GetRoomTerrainAsync(roomName, encoded, shard, ct));

    /// <summary>Gets room status.</summary>
    [McpServerTool(Name = "get_room_status"), Description("Get status information for a room (ownership, reservation, etc).")]
    public async Task<string> GetRoomStatus(
        [Description("Room name (e.g., 'W1N1')")] string roomName,
        [Description("Shard name (official servers; default from SCREEPS_SHARD)")] string? shard = null,
        CancellationToken ct = default) => Ser(await screeps.GetRoomStatusAsync(roomName, shard, ct));

    /// <summary>Gets objects in a room.</summary>
    [McpServerTool(Name = "get_room_objects"), Description("Get the objects in a room (structures, creeps, resources, controller). Works without a running bot.")]
    public async Task<string> GetRoomObjects(
        [Description("Room name (e.g., 'W1N1')")] string roomName,
        [Description("Shard name (official servers; default from SCREEPS_SHARD)")] string? shard = null,
        CancellationToken ct = default) => Ser(await screeps.GetRoomObjectsAsync(roomName, shard, ct));

    /// <summary>Gets a room overview.</summary>
    [McpServerTool(Name = "get_room_overview"), Description("Get owner and statistics overview for a room over an interval.")]
    public async Task<string> GetRoomOverview(
        [Description("Room name (e.g., 'W1N1')")] string roomName,
        [Description("Interval: 8 (hour), 180 (day) or 1440 (week)")] int interval = 8,
        [Description("Shard name (official servers; default from SCREEPS_SHARD)")] string? shard = null,
        CancellationToken ct = default) => Ser(await screeps.GetRoomOverviewAsync(roomName, interval, shard, ct));

    /// <summary>Gets map statistics.</summary>
    [McpServerTool(Name = "get_map_stats"), Description("Get map statistics (for example ownership) for a list of rooms.")]
    public async Task<string> GetMapStats(
        [Description("Room names")] string[] rooms,
        [Description("Statistic name, e.g. 'owner0' (default), 'claim0', 'creepsLost0'")] string statName = "owner0",
        [Description("Shard name (official servers; default from SCREEPS_SHARD)")] string? shard = null,
        CancellationToken ct = default) => Ser(await screeps.GetMapStatsAsync(rooms, statName, shard, ct));

    /// <summary>Gets the world size.</summary>
    [McpServerTool(Name = "get_world_size"), Description("Get the width and height of a shard's world map, in rooms.")]
    public async Task<string> GetWorldSize(
        [Description("Shard name (official servers; default from SCREEPS_SHARD)")] string? shard = null,
        CancellationToken ct = default) => Ser(await screeps.GetWorldSizeAsync(shard, ct));

    /// <summary>Gets shard information.</summary>
    [McpServerTool(Name = "get_shards_info"), Description("Get information about all shards (official servers).")]
    public async Task<string> GetShardsInfo(CancellationToken ct = default) => Ser(await screeps.GetShardsInfoAsync(ct));

    /// <summary>Gets the game tick.</summary>
    [McpServerTool(Name = "get_game_time"), Description("Get current game time/tick for a shard.")]
    public async Task<string> GetGameTime(
        [Description("Shard name (official servers; default from SCREEPS_SHARD)")] string? shard = null,
        CancellationToken ct = default) => Ser(await screeps.GetGameTimeAsync(shard, ct));

    // ---- User ----

    /// <summary>Gets user information.</summary>
    [McpServerTool(Name = "get_user_info"), Description("Get current user information (username, GCL, CPU, etc).")]
    public async Task<string> GetUserInfo(CancellationToken ct = default) => Ser(await screeps.GetUserInfoAsync(ct));

    /// <summary>Gets the user overview.</summary>
    [McpServerTool(Name = "get_user_overview"), Description("Get the user's statistics overview over an interval.")]
    public async Task<string> GetUserOverview(
        [Description("Interval: 8 (hour), 180 (day) or 1440 (week)")] int interval = 8,
        [Description("Statistic name (default 'energyControl')")] string statName = "energyControl",
        CancellationToken ct = default) => Ser(await screeps.GetUserOverviewAsync(interval, statName, ct));

    /// <summary>Gets user statistics.</summary>
    [McpServerTool(Name = "get_user_stats"), Description("Get the user's statistics over an interval.")]
    public async Task<string> GetUserStats(
        [Description("Interval: 8 (hour), 180 (day) or 1440 (week)")] int interval = 8,
        CancellationToken ct = default) => Ser(await screeps.GetUserStatsAsync(interval, ct));

    /// <summary>Gets API token information.</summary>
    [McpServerTool(Name = "get_token_info"), Description("Show what the configured API token is allowed to do (permissions and rate limits).")]
    public async Task<string> GetTokenInfo(CancellationToken ct = default) => Ser(await screeps.GetTokenInfoAsync(ct));

    // ---- Diagnostics ----

    /// <summary>Analyzes CPU and memory usage.</summary>
    [McpServerTool(Name = "analyze_performance"), Description("Analyze bot performance: CPU bucket and usage, GCL, room and creep counts. Needs a running bot and the console WebSocket.")]
    public async Task<string> AnalyzePerformance(CancellationToken ct = default) => Ser(await screeps.AnalyzePerformanceAsync(ct));

    /// <summary>Checks console output for errors.</summary>
    [McpServerTool(Name = "check_for_errors"), Description("Check buffered console logs and runtime errors for errors or exceptions.")]
    public string CheckForErrors() => Ser(screeps.CheckForErrors());

    /// <summary>Diagnoses common bot problems.</summary>
    [McpServerTool(Name = "troubleshoot_bot"), Description("Comprehensive bot health check. Analyzes performance, checks for errors, examines memory, and provides recommendations.")]
    public async Task<string> TroubleshootBot(CancellationToken ct = default) => Ser(await screeps.TroubleshootBotAsync(ct));
}
