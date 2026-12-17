using ScreepsMcp.Screeps;

namespace ScreepsMcp.Endpoints;

public static class DiagnosticsEndpoints
{
    public static RouteGroupBuilder MapDiagnosticsEndpoints(this RouteGroupBuilder g)
    {
        var d = g.MapGroup("/diagnostics");
        d.MapGet("/performance", async (ScreepsService s, CancellationToken ct) => Results.Ok(await s.AnalyzePerformanceAsync(ct)));
        d.MapGet("/errors", async (ScreepsService s, CancellationToken ct) => Results.Ok(await s.CheckForErrorsAsync(ct)));
        d.MapGet("/troubleshoot", async (ScreepsService s, CancellationToken ct) => Results.Ok(await s.TroubleshootBotAsync(ct)));
        return g;
    }
}
