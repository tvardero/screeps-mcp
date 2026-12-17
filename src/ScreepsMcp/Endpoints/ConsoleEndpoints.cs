using ScreepsMcp.Screeps;

namespace ScreepsMcp.Endpoints;

public static class ConsoleEndpoints
{
    public sealed record ExecuteCommandRequest(string Command);

    public static RouteGroupBuilder MapConsoleEndpoints(this RouteGroupBuilder g)
    {
        g.MapGet("/console", async (bool? clearBuffer, ScreepsService s, CancellationToken ct) =>
            Results.Ok(await s.GetConsoleAsync(clearBuffer ?? false, ct)));
        g.MapPost("/console", async (ExecuteCommandRequest r, ScreepsService s, CancellationToken ct) =>
            Results.Ok(await s.ExecuteCommandAsync(r.Command, ct)));
        return g;
    }
}
