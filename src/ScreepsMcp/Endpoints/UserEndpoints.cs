using ScreepsMcp.Screeps;

namespace ScreepsMcp.Endpoints;

public static class UserEndpoints
{
    public static RouteGroupBuilder MapUserEndpoints(this RouteGroupBuilder g)
    {
        g.MapGet("/user", async (ScreepsService s, CancellationToken ct) => Results.Ok(await s.GetUserInfoAsync(ct)));
        g.MapGet("/game-time", async (string? shard, ScreepsService s, CancellationToken ct) =>
            Results.Ok(await s.GetGameTimeAsync(shard, ct)));
        return g;
    }
}
