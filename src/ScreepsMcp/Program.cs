using ScreepsMcp.Endpoints;
using Microsoft.Extensions.Options;
using ScreepsMcp.Screeps;

var builder = WebApplication.CreateBuilder(args);

builder.Configuration.AddEnvironmentVariables("SCREEPS_");

builder.Services.AddOptions<ScreepsOptions>()
    .Bind(builder.Configuration)
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.AddSingleton<ConsoleBuffer>();
builder.Services.AddHttpClient<ScreepsApiClient>((sp, http) =>
{
    var o = sp.GetRequiredService<IOptions<ScreepsOptions>>().Value;
    http.BaseAddress = new Uri(o.Server.TrimEnd('/') + "/");
});
builder.Services.AddSingleton<ScreepsConsoleSocket>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<ScreepsConsoleSocket>());
builder.Services.AddTransient<ScreepsService>();
builder.Services.AddMcpServer()
    .WithHttpTransport(o => o.SessionMode = ModelContextProtocol.AspNetCore.HttpServerSessionMode.Stateless)
    .WithToolsFromAssembly();

var app = builder.Build();

app.MapMcp("/mcp");
app.MapScreepsEndpoints();

app.Run();
