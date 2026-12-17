using ScreepsMcp.Screeps;

namespace ScreepsMcp.Endpoints;

public static class MemoryEndpoints
{
    public sealed record SetMemoryRequest(string Path, string Value);

    public static RouteGroupBuilder MapMemoryEndpoints(this RouteGroupBuilder g)
    {
        g.MapGet("/memory", async (string? path, ScreepsService s, CancellationToken ct) =>
            Results.Ok(await s.GetMemoryAsync(path ?? "", ct)));
        g.MapPost("/memory", async (SetMemoryRequest r, ScreepsService s, CancellationToken ct) =>
            Results.Ok(await s.SetMemoryAsync(r.Path, r.Value, ct)));
        return g;
    }
}
