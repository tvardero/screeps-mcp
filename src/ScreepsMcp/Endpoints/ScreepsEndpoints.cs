namespace ScreepsMcp.Endpoints;

/// <summary>Registers all minimal API endpoint groups. Program.cs only calls this.</summary>
public static class ScreepsEndpoints
{
    public static IEndpointRouteBuilder MapScreepsEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapHealthEndpoints();
        var api = app.MapGroup("/api").WithTags("Screeps");
        api.MapCodeEndpoints();
        api.MapConsoleEndpoints();
        api.MapMemoryEndpoints();
        api.MapRoomEndpoints();
        api.MapUserEndpoints();
        api.MapDiagnosticsEndpoints();
        return app;
    }
}
