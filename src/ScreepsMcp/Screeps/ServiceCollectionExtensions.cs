using System.Net.Http.Headers;
using System.Text;
using Microsoft.Extensions.Options;

namespace ScreepsMcp.Screeps;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddScreeps(this IServiceCollection services, Microsoft.Extensions.Configuration.IConfiguration configuration)
    {
        services.Configure<ScreepsOptions>(o =>
        {
            // Same env var names as the original Node.js server.
            string Env(string n, string d = "") => Environment.GetEnvironmentVariable(n) is { Length: > 0 } v ? v : d;
            o.Token = Env("SCREEPS_TOKEN");
            o.Email = Env("SCREEPS_EMAIL");
            o.Password = Env("SCREEPS_PASSWORD");
            o.Server = Env("SCREEPS_SERVER", o.Server).TrimEnd('/');
            o.Branch = Env("SCREEPS_BRANCH", o.Branch);
        });

        services.AddSingleton<ConsoleBuffer>();
        services.AddHttpClient<ScreepsApiClient>((sp, http) =>
        {
            var o = sp.GetRequiredService<IOptions<ScreepsOptions>>().Value;
            http.BaseAddress = new Uri(o.Server + "/");
            if (o.Token.Length > 0)
                http.DefaultRequestHeaders.Add("X-Token", o.Token);
            else if (o.Email.Length > 0 && o.Password.Length > 0)
                http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
                    "Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{o.Email}:{o.Password}")));
            // No credentials: requests fail with a clear error in ScreepsApiClient.
        });
        services.AddSingleton<ScreepsConsoleSocket>();
        services.AddHostedService(sp => sp.GetRequiredService<ScreepsConsoleSocket>());
        services.AddTransient<ScreepsService>();
        return services;
    }
}
