using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using tvardero.ScreepsMcp;
using tvardero.ScreepsMcp.Screeps;

var builder = Host.CreateApplicationBuilder(args);

builder.Configuration.AddEnvironmentVariables("SCREEPS_");

// stdout carries the MCP protocol; all logs go to stderr.
builder.Logging.ClearProviders();
builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);

builder.Services.AddOptionsWithValidateOnStart<ScreepsOptions>()
    .Bind(builder.Configuration)
    .ValidateDataAnnotations();
builder.Services.AddSingleton<ConsoleBuffer>();
builder.Services.AddHttpClient<ScreepsApiClient>((sp, http) =>
{
    var o = sp.GetRequiredService<IOptions<ScreepsOptions>>().Value;
    http.BaseAddress = new Uri(o.Server.EndsWith('/') ? o.Server : o.Server + "/");
});
builder.Services.AddSingleton<ScreepsConsoleSocket>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<ScreepsConsoleSocket>());
builder.Services.AddTransient<ScreepsService>();
builder.Services.AddMcpServer()
    .WithStdioServerTransport()
    .WithTools<ScreepsTools>();

builder.Build().Run();
