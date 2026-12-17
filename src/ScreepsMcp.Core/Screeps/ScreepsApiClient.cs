using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;
using ModelContextProtocol;

namespace tvardero.ScreepsMcp.Screeps;

/// <summary>
/// Thin wrapper over the Screeps HTTP API. Handles auth headers, token refresh (x-token response header)
/// and rate limits (global 429: short retries; endpoint 429: error with reset time).
/// </summary>
public sealed class ScreepsApiClient
{
    private const int MaxGlobalRateLimitRetries = 3;

    private readonly HttpClient http;
    private readonly IOptions<ScreepsOptions> options;
    private string? token;

    /// <summary>Creates the client over a typed <see cref="HttpClient"/>.</summary>
    public ScreepsApiClient(HttpClient http, IOptions<ScreepsOptions> options)
    {
        this.http = http;
        this.options = options;
    }

    /// <summary>The bound configuration.</summary>
    public ScreepsOptions Options => options.Value;

    /// <summary>Whether a token or an email and password are configured.</summary>
    public bool HasCredentials =>
        Options.Token.Length > 0 || (Options.Email.Length > 0 && Options.Password.Length > 0);

    /// <summary>Token used for HTTP and WebSocket auth: the API token, a token from sign-in, or the latest refreshed one.</summary>
    public string? CurrentToken => token ?? (Options.Token.Length > 0 ? Options.Token : null);

    private async Task EnsureCredentialsAsync(CancellationToken ct)
    {
        if (!HasCredentials)
            throw new McpException(
                "No authentication provided. Set SCREEPS_TOKEN or SCREEPS_EMAIL/SCREEPS_PASSWORD environment variables.");
        if (CurrentToken is not null) return;

        // Email/password sign-in exists only on private servers; official servers (screeps.com) require API tokens.
        if (new Uri(Options.Server).Host.EndsWith("screeps.com", StringComparison.OrdinalIgnoreCase))
            throw new McpException(
                "Email/password authentication is not supported on official servers. Create an API token in your Screeps account settings and set SCREEPS_TOKEN.");

        using var res = await http.PostAsJsonAsync("api/auth/signin",
            new { email = Options.Email, password = Options.Password }, ct);
        var body = await ReadBodyAsync(res, ct);
        EnsureSuccess(res.StatusCode, body);
        token = body?["token"]?.GetValue<string>() ?? throw new McpException("Sign-in did not return a token");
    }

    private HttpRequestMessage Build(HttpMethod method, string url, object? payload)
    {
        var req = new HttpRequestMessage(method, url);
        if (payload is not null) req.Content = JsonContent.Create(payload);
        if (CurrentToken is { } t)
        {
            req.Headers.Add("X-Token", t);
            req.Headers.Add("X-Username", t); // node-screeps-api sends the token in both headers
        }
        return req;
    }

    /// <summary>Sends an authenticated GET and returns the status code and parsed JSON body.</summary>
    public Task<(HttpStatusCode Status, JsonNode? Body)> GetAsync(string url, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Get, url, null, ct);

    /// <summary>Sends an authenticated POST with a JSON payload and returns the status code and parsed JSON body.</summary>
    public Task<(HttpStatusCode Status, JsonNode? Body)> PostAsync(string url, object payload, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Post, url, payload, ct);

    /// <summary>GET that throws McpException on any non-success status.</summary>
    public async Task<JsonNode?> GetJsonAsync(string url, CancellationToken ct = default)
    {
        var (status, body) = await GetAsync(url, ct);
        EnsureSuccess(status, body);
        return body;
    }

    /// <summary>POST that throws McpException on any non-success status.</summary>
    public async Task<JsonNode?> PostJsonAsync(string url, object payload, CancellationToken ct = default)
    {
        var (status, body) = await PostAsync(url, payload, ct);
        EnsureSuccess(status, body);
        return body;
    }

    private async Task<(HttpStatusCode Status, JsonNode? Body)> SendAsync(
        HttpMethod method, string url, object? payload, CancellationToken ct)
    {
        await EnsureCredentialsAsync(ct);
        for (var attempt = 0; ; attempt++)
        {
            using var req = Build(method, url, payload);
            using var res = await http.SendAsync(req, ct);

            // The server may issue a fresh token in the x-token response header.
            if (res.Headers.TryGetValues("X-Token", out var tokens) && tokens.FirstOrDefault() is { Length: > 0 } fresh)
                token = fresh;

            if (res.StatusCode != HttpStatusCode.TooManyRequests)
                return (res.StatusCode, await ReadBodyAsync(res, ct));

            // Endpoint-specific limits send x-ratelimit-* headers (reset = UTC epoch seconds) and reset after
            // an hour or a day, so they are reported instead of retried. Global limit (120/min) resets quickly.
            if (res.Headers.TryGetValues("X-RateLimit-Reset", out var resets)
                && long.TryParse(resets.FirstOrDefault(), out var resetEpoch))
            {
                var seconds = Math.Max(0, resetEpoch - DateTimeOffset.UtcNow.ToUnixTimeSeconds());
                throw new McpException(
                    $"Rate limit exceeded for {method} {url.Split('?')[0]}. Resets in {seconds} seconds.");
            }
            if (attempt >= MaxGlobalRateLimitRetries)
                throw new McpException("Global rate limit (120 requests per minute) exceeded. Try again shortly.");
            await Task.Delay(Random.Shared.Next(500, 1500), ct);
        }
    }

    private static async Task<JsonNode?> ReadBodyAsync(HttpResponseMessage res, CancellationToken ct)
    {
        var text = await res.Content.ReadAsStringAsync(ct);
        if (text.Length == 0) return null;
        try { return JsonNode.Parse(text); }
        catch (System.Text.Json.JsonException) { return JsonValue.Create(text); }
    }

    /// <summary>Throws <see cref="ModelContextProtocol.McpException"/> when the status is not a success code.</summary>
    public static void EnsureSuccess(HttpStatusCode status, JsonNode? body)
    {
        if ((int)status is >= 200 and < 300) return;
        throw new McpException($"Screeps API returned {(int)status} {status}: {body?.ToJsonString()}");
    }
}
