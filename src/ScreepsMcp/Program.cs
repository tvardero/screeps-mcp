using ScreepsMcp.Endpoints;
using ScreepsMcp.Screeps;

var builder = WebApplication.CreateBuilder(args);

builder.Configuration.AddEnvironmentVariables("SCREEPS_");

builder.Services.AddScreeps(builder.Configuration);
builder.Services.AddMcpServer()
    .WithHttpTransport(o => o.SessionMode = ModelContextProtocol.AspNetCore.HttpServerSessionMode.Stateless)
    .WithToolsFromAssembly();

var app = builder.Build();

app.MapMcp("/mcp");
app.MapScreepsEndpoints();

app.Run();
