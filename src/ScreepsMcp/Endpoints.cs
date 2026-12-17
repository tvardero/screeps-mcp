using ScreepsMcp.Screeps;

namespace ScreepsMcp;

public sealed record UploadCodeRequest(string MainJsPath, string? Branch);

public sealed record ExecuteCommandRequest(string Command);

public sealed record SetMemoryRequest(string Path, string Value);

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

            var g = app.MapGroup("/api").WithTags("Screeps");

            g.MapPost("/code", async (UploadCodeRequest r, ScreepsService s, CancellationToken ct) =>
                Results.Ok(await s.UploadCodeAsync(r.MainJsPath, r.Branch, ct)));

            g.MapGet("/console", async (bool? clearBuffer, ScreepsService s, CancellationToken ct) =>
                Results.Ok(await s.GetConsoleAsync(clearBuffer ?? false, ct)));
            g.MapPost("/console", async (ExecuteCommandRequest r, ScreepsService s, CancellationToken ct) =>
                Results.Ok(await s.ExecuteCommandAsync(r.Command, ct)));

            g.MapGet("/memory", async (string? path, ScreepsService s, CancellationToken ct) =>
                Results.Ok(await s.GetMemoryAsync(path ?? "", ct)));
            g.MapPost("/memory", async (SetMemoryRequest r, ScreepsService s, CancellationToken ct) =>
                Results.Ok(await s.SetMemoryAsync(r.Path, r.Value, ct)));

            var rooms = g.MapGroup("/rooms");
            rooms.MapGet("/{room}/terrain", async (string room, bool? encoded, string? shard, ScreepsService s, CancellationToken ct) =>
                Results.Json(await s.GetRoomTerrainAsync(room, encoded ?? false, shard, ct)));
            rooms.MapGet("/{room}/status", async (string room, string? shard, ScreepsService s, CancellationToken ct) =>
                Results.Json(await s.GetRoomStatusAsync(room, shard, ct)));
            rooms.MapGet("/{room}/objects", async (string room, ScreepsService s, CancellationToken ct) =>
                Results.Ok(await s.GetRoomObjectsAsync(room, ct)));

            g.MapGet("/user", async (ScreepsService s, CancellationToken ct) => Results.Ok(await s.GetUserInfoAsync(ct)));
            g.MapGet("/game-time", async (string? shard, ScreepsService s, CancellationToken ct) =>
                Results.Ok(await s.GetGameTimeAsync(shard, ct)));

            var diagnostics = g.MapGroup("/diagnostics");
            diagnostics.MapGet("/performance", async (ScreepsService s, CancellationToken ct) => Results.Ok(await s.AnalyzePerformanceAsync(ct)));
            diagnostics.MapGet("/errors", async (ScreepsService s, CancellationToken ct) => Results.Ok(await s.CheckForErrorsAsync(ct)));
            diagnostics.MapGet("/troubleshoot", async (ScreepsService s, CancellationToken ct) => Results.Ok(await s.TroubleshootBotAsync(ct)));

            return app;
        }
    }
}
