using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;

namespace ScreepsMcp.Screeps;

/// <summary>Thin wrapper over the Screeps HTTP API (mirrors the axios calls in the original index.js).</summary>
public sealed class ScreepsApiClient(HttpClient http, IOptions<ScreepsOptions> options)
{
    public ScreepsOptions Options => options.Value;

    public bool HasCredentials =>
        Options.Token.Length > 0 || (Options.Email.Length > 0 && Options.Password.Length > 0);

    private void EnsureCredentials()
    {
        if (!HasCredentials)
            throw new InvalidOperationException(
                "No authentication provided. Set SCREEPS_TOKEN or SCREEPS_EMAIL/SCREEPS_PASSWORD environment variables.");
    }

    public async Task<(HttpStatusCode Status, JsonNode? Body)> GetAsync(string url, CancellationToken ct = default)
    {
        EnsureCredentials();
        using var res = await http.GetAsync(url, ct);
        return (res.StatusCode, await ReadBodyAsync(res, ct));
    }

    public async Task<(HttpStatusCode Status, JsonNode? Body)> PostAsync(string url, object payload, CancellationToken ct = default)
    {
        EnsureCredentials();
        using var res = await http.PostAsJsonAsync(url, payload, ct);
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
