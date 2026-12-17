using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ScreepsMcp.Screeps;

var builder = Host.CreateApplicationBuilder(args);

builder.Configuration.AddEnvironmentVariables("SCREEPS_");

// stdout carries the MCP protocol; all logs go to stderr.
builder.Logging.ClearProviders();
builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);

builder.Services.AddScreeps(builder.Configuration);
builder.Services.AddMcpServer()
    .WithStdioServerTransport()
    .WithToolsFromAssembly();

builder.Build().Run();
