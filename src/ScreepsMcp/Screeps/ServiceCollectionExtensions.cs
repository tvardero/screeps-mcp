using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace ScreepsMcp.Screeps;

public static class ServiceCollectionExtensions
{
    /// <summary>Binds <see cref="ScreepsOptions"/> from the given configuration (expects the SCREEPS_ env source to be added).</summary>
    public static IServiceCollection AddScreeps(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<ScreepsOptions>()
            .Bind(configuration)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddSingleton<ConsoleBuffer>();
        services.AddHttpClient<ScreepsApiClient>((sp, http) =>
        {
            var o = sp.GetRequiredService<IOptions<ScreepsOptions>>().Value;
            http.BaseAddress = new Uri(o.Server.TrimEnd('/') + "/");
        });
        services.AddSingleton<ScreepsConsoleSocket>();
        services.AddHostedService(sp => sp.GetRequiredService<ScreepsConsoleSocket>());
        services.AddTransient<ScreepsService>();
        return services;
    }
}
