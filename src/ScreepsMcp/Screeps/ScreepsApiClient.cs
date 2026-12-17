using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;

namespace ScreepsMcp.Screeps;

/// <summary>Thin wrapper over the Screeps HTTP API (mirrors the axios calls in the original index.js).</summary>
public sealed class ScreepsApiClient
{
    private readonly HttpClient http;
    private readonly IOptions<ScreepsOptions> options;

    public ScreepsApiClient(HttpClient http, IOptions<ScreepsOptions> options)
    {
        this.http = http;
        this.options = options;
    }

    public ScreepsOptions Options => options.Value;

    private string? _signedInToken;

    public bool HasCredentials =>
        Options.Token.Length > 0 || (Options.Email.Length > 0 && Options.Password.Length > 0);

    /// <summary>Token used for HTTP and WebSocket auth (API token, or one obtained via POST /api/auth/signin).</summary>
    public string? CurrentToken => Options.Token.Length > 0 ? Options.Token : _signedInToken;

    private async Task EnsureCredentialsAsync(CancellationToken ct)
    {
        if (!HasCredentials)
            throw new InvalidOperationException(
                "No authentication provided. Set SCREEPS_TOKEN or SCREEPS_EMAIL/SCREEPS_PASSWORD environment variables.");
        if (Options.Token.Length == 0 && _signedInToken is null)
        {
            // Screeps API: token-based. Password users obtain a token via /api/auth/signin (private servers).
            using var res = await http.PostAsJsonAsync("api/auth/signin",
                new { email = Options.Email, password = Options.Password }, ct);
            var body = await ReadBodyAsync(res, ct);
            EnsureSuccess(res.StatusCode, body);
            _signedInToken = body?["token"]?.GetValue<string>()
                ?? throw new InvalidOperationException("Sign-in did not return a token");
        }
    }

    private HttpRequestMessage Build(HttpMethod method, string url, HttpContent? content = null)
    {
        var req = new HttpRequestMessage(method, url) { Content = content };
        if (CurrentToken is { } t)
        {
            req.Headers.Add("X-Token", t);
            req.Headers.Add("X-Username", t); // node-screeps-api sends the token in both headers
        }
        return req;
    }

    public async Task<(HttpStatusCode Status, JsonNode? Body)> GetAsync(string url, CancellationToken ct = default)
    {
        await EnsureCredentialsAsync(ct);
        using var res = await http.SendAsync(Build(HttpMethod.Get, url), ct);
        return (res.StatusCode, await ReadBodyAsync(res, ct));
    }

    public async Task<(HttpStatusCode Status, JsonNode? Body)> PostAsync(string url, object payload, CancellationToken ct = default)
    {
        await EnsureCredentialsAsync(ct);
        using var res = await http.SendAsync(Build(HttpMethod.Post, url, JsonContent.Create(payload)), ct);
        return (res.StatusCode, await ReadBodyAsync(res, ct));
    }

    private static async Task<JsonNode?> ReadBodyAsync(HttpResponseMessage res, CancellationToken ct)
    {
        var text = await res.Content.ReadAsStringAsync(ct);
        if (text.Length == 0) return null;
        try { return JsonNode.Parse(text); }
        catch (System.Text.Json.JsonException) { return JsonValue.Create(text); }
    }

    public static void EnsureSuccess(HttpStatusCode status, JsonNode? body)
    {
        if ((int)status is >= 200 and < 300) return;
        throw new HttpRequestException($"Screeps API returned {(int)status} {status}: {body?.ToJsonString()}", null, status);
    }
}
