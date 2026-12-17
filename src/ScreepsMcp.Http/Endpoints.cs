using ModelContextProtocol;
using tvardero.ScreepsMcp.Screeps;

namespace tvardero.ScreepsMcp;

/// <summary>Body of POST /api/code.</summary>
/// <param name="MainJsPath">Path to a single main.js file.</param>
/// <param name="Directory">Directory of .js and .wasm modules to upload.</param>
/// <param name="Branch">Target branch; the configured branch when omitted.</param>
public sealed record UploadCodeRequest(string? MainJsPath, string? Directory, string? Branch);

/// <summary>Body of POST /api/console.</summary>
/// <param name="Command">JavaScript expression to run in the game console.</param>
/// <param name="Shard">Shard name; the configured shard when omitted.</param>
/// <param name="WaitSeconds">Seconds to wait for the result.</param>
public sealed record ExecuteCommandRequest(string Command, string? Shard, int? WaitSeconds);

/// <summary>Body of POST /api/memory.</summary>
/// <param name="Path">Memory path; must not be empty.</param>
/// <param name="Value">JSON value to store.</param>
/// <param name="Shard">Shard name; the configured shard when omitted.</param>
public sealed record SetMemoryRequest(string Path, string Value, string? Shard);

/// <summary>Body of POST /api/memory/segments/{segment}.</summary>
/// <param name="Data">Segment contents.</param>
/// <param name="Shard">Shard name; the configured shard when omitted.</param>
public sealed record SetMemorySegmentRequest(string Data, string? Shard);

/// <summary>Body of POST /api/branches/active.</summary>
/// <param name="Branch">Branch to activate.</param>
/// <param name="ActiveName">Active slot name (activeWorld or activeSim).</param>
public sealed record SetActiveBranchRequest(string Branch, string? ActiveName);

/// <summary>Body of POST /api/branches/clone.</summary>
/// <param name="Branch">Branch to clone.</param>
/// <param name="NewName">Name of the new branch.</param>
public sealed record CloneBranchRequest(string Branch, string NewName);

/// <summary>Body of POST /api/rooms/map-stats.</summary>
/// <param name="Rooms">Room names to query.</param>
/// <param name="StatName">Statistic name, for example owner0.</param>
/// <param name="Shard">Shard name; the configured shard when omitted.</param>
public sealed record MapStatsRequest(string[] Rooms, string? StatName, string? Shard);

/// <summary>REST endpoints of the HTTP host.</summary>
public static class Endpoints
{
    extension(IEndpointRouteBuilder app)
    {
        /// <summary>Maps /health and the REST mirror of the MCP tools under /api.</summary>
        public IEndpointRouteBuilder MapScreepsEndpoints()
        {
            app.MapGet("/health", (ConsoleBuffer buffer, ScreepsApiClient api) => Results.Ok(new
            {
                status = "ok",
                credentialsConfigured = api.HasCredentials,
                webSocket = buffer.Status
            }));

            // Caller-actionable errors (McpException) become 400 problem details; anything else stays a generic 500.
            var g = app.MapGroup("/api").WithTags("Screeps").AddEndpointFilter(async (context, next) =>
            {
                try { return await next(context); }
                catch (McpException ex) { return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest); }
            });

            g.MapGet("/user", async (ScreepsService s, CancellationToken ct) => Results.Ok(await s.GetUserInfoAsync(ct)));
            g.MapGet("/user/overview", async (int? interval, string? statName, ScreepsService s, CancellationToken ct) =>
                Results.Json(await s.GetUserOverviewAsync(interval ?? 8, statName ?? "energyControl", ct)));
            g.MapGet("/user/stats", async (int? interval, ScreepsService s, CancellationToken ct) =>
                Results.Json(await s.GetUserStatsAsync(interval ?? 8, ct)));
            g.MapGet("/token", async (ScreepsService s, CancellationToken ct) => Results.Json(await s.GetTokenInfoAsync(ct)));
            g.MapGet("/game-time", async (string? shard, ScreepsService s, CancellationToken ct) =>
                Results.Ok(await s.GetGameTimeAsync(shard, ct)));
            g.MapGet("/world-size", async (string? shard, ScreepsService s, CancellationToken ct) =>
                Results.Json(await s.GetWorldSizeAsync(shard, ct)));
            g.MapGet("/shards", async (ScreepsService s, CancellationToken ct) => Results.Json(await s.GetShardsInfoAsync(ct)));

            var rooms = g.MapGroup("/rooms");
            rooms.MapPost("/map-stats", async (MapStatsRequest r, ScreepsService s, CancellationToken ct) =>
                Results.Json(await s.GetMapStatsAsync(r.Rooms, r.StatName ?? "owner0", r.Shard, ct)));
            rooms.MapGet("/{room}/terrain", async (string room, bool? encoded, string? shard, ScreepsService s, CancellationToken ct) =>
                Results.Json(await s.GetRoomTerrainAsync(room, encoded ?? false, shard, ct)));
            rooms.MapGet("/{room}/status", async (string room, string? shard, ScreepsService s, CancellationToken ct) =>
                Results.Json(await s.GetRoomStatusAsync(room, shard, ct)));
            rooms.MapGet("/{room}/objects", async (string room, string? shard, ScreepsService s, CancellationToken ct) =>
                Results.Json(await s.GetRoomObjectsAsync(room, shard, ct)));
            rooms.MapGet("/{room}/overview", async (string room, int? interval, string? shard, ScreepsService s, CancellationToken ct) =>
                Results.Json(await s.GetRoomOverviewAsync(room, interval ?? 8, shard, ct)));

            g.MapPost("/code", async (UploadCodeRequest r, ScreepsService s, CancellationToken ct) =>
                Results.Ok(await s.UploadCodeAsync(r.MainJsPath, r.Directory, r.Branch, ct)));

            var branches = g.MapGroup("/branches");
            branches.MapGet("/", async (ScreepsService s, CancellationToken ct) => Results.Json(await s.ListBranchesAsync(ct)));
            branches.MapPost("/active", async (SetActiveBranchRequest r, ScreepsService s, CancellationToken ct) =>
                Results.Json(await s.SetActiveBranchAsync(r.Branch, r.ActiveName ?? "activeWorld", ct)));
            branches.MapPost("/clone", async (CloneBranchRequest r, ScreepsService s, CancellationToken ct) =>
                Results.Json(await s.CloneBranchAsync(r.Branch, r.NewName, ct)));
            branches.MapDelete("/{branch}", async (string branch, ScreepsService s, CancellationToken ct) =>
                Results.Json(await s.DeleteBranchAsync(branch, ct)));

            g.MapGet("/console", (bool? clearBuffer, ScreepsService s) => Results.Ok(s.GetConsole(clearBuffer ?? false)));
            g.MapPost("/console", async (ExecuteCommandRequest r, ScreepsService s, CancellationToken ct) =>
                Results.Ok(await s.ExecuteCommandAsync(r.Command, r.Shard, r.WaitSeconds ?? 5, ct)));

            g.MapGet("/memory", async (string? path, string? shard, ScreepsService s, CancellationToken ct) =>
                Results.Ok(await s.GetMemoryAsync(path ?? "", shard, ct)));
            g.MapPost("/memory", async (SetMemoryRequest r, ScreepsService s, CancellationToken ct) =>
                Results.Ok(await s.SetMemoryAsync(r.Path, r.Value, r.Shard, ct)));
            g.MapGet("/memory/segments/{segment:int}", async (int segment, string? shard, ScreepsService s, CancellationToken ct) =>
                Results.Ok(await s.GetMemorySegmentAsync(segment, shard, ct)));
            g.MapPost("/memory/segments/{segment:int}", async (int segment, SetMemorySegmentRequest r, ScreepsService s, CancellationToken ct) =>
                Results.Ok(await s.SetMemorySegmentAsync(segment, r.Data, r.Shard, ct)));

            var diagnostics = g.MapGroup("/diagnostics");
            diagnostics.MapGet("/performance", async (ScreepsService s, CancellationToken ct) => Results.Ok(await s.AnalyzePerformanceAsync(ct)));
            diagnostics.MapGet("/errors", (ScreepsService s) => Results.Ok(s.CheckForErrors()));
            diagnostics.MapGet("/troubleshoot", async (ScreepsService s, CancellationToken ct) => Results.Ok(await s.TroubleshootBotAsync(ct)));

            return app;
        }
    }
}
