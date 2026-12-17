using ScreepsMcp.Screeps;

namespace ScreepsMcp.Endpoints;

public static class HealthEndpoints
{
    public static IEndpointRouteBuilder MapHealthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/health", (ConsoleBuffer buffer, ScreepsApiClient api) => Results.Ok(new
        {
            status = "ok",
            credentialsConfigured = api.HasCredentials,
            webSocket = buffer.Status
        }));
        return app;
    }
}
