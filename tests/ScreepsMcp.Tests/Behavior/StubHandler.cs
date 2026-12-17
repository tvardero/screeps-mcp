using System.Net;
using System.Text;

namespace tvardero.ScreepsMcp.Tests.Behavior;

public sealed record StubRequest(HttpMethod Method, Uri Uri, IReadOnlyDictionary<string, string> Headers, string Body);

/// <summary>Replaces the network for unit tests: records requests and answers from a delegate.</summary>
public sealed class StubHandler : HttpMessageHandler
{
    private readonly Func<StubRequest, HttpResponseMessage> respond;
    private readonly List<StubRequest> requests = [];

    public StubHandler(Func<StubRequest, HttpResponseMessage> respond)
    {
        this.respond = respond;
    }

    public IReadOnlyList<StubRequest> Requests => requests;

    public static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var headers = request.Headers.ToDictionary(h => h.Key, h => string.Join(",", h.Value));
        var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
        var recorded = new StubRequest(request.Method, request.RequestUri!, headers, body);
        requests.Add(recorded);
        return respond(recorded);
    }
}
