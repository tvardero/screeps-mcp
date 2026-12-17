using ScreepsMcp.Screeps;

namespace ScreepsMcp.Endpoints;

public static class CodeEndpoints
{
    public sealed record UploadCodeRequest(string MainJsPath, string? Branch);

    public static RouteGroupBuilder MapCodeEndpoints(this RouteGroupBuilder g)
    {
        g.MapPost("/code", async (UploadCodeRequest r, ScreepsService s, CancellationToken ct) =>
            Results.Ok(await s.UploadCodeAsync(r.MainJsPath, r.Branch, ct)));
        return g;
    }
}
