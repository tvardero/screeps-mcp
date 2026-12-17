using ScreepsMcp.Screeps;

namespace ScreepsMcp.Endpoints;

public static class RoomEndpoints
{
    public static RouteGroupBuilder MapRoomEndpoints(this RouteGroupBuilder g)
    {
        var rooms = g.MapGroup("/rooms");
        rooms.MapGet("/{room}/terrain", async (string room, bool? encoded, string? shard, ScreepsService s, CancellationToken ct) =>
            Results.Json(await s.GetRoomTerrainAsync(room, encoded ?? false, shard, ct)));
        rooms.MapGet("/{room}/status", async (string room, string? shard, ScreepsService s, CancellationToken ct) =>
            Results.Json(await s.GetRoomStatusAsync(room, shard, ct)));
        rooms.MapGet("/{room}/objects", async (string room, ScreepsService s, CancellationToken ct) =>
            Results.Ok(await s.GetRoomObjectsAsync(room, ct)));
        return g;
    }
}
