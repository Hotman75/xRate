using System.Net;
using System.Text;

namespace xRate.Core.Tests.Rates;

/// <summary>
/// Fake HTTP handler answering by URL (the most recently registered matching route wins).
/// Records every request (URL, If-None-Match). Unmatched URLs answer 404. Nothing leaves the machine.
/// </summary>
internal sealed class RoutingHttpHandler : HttpMessageHandler
{
    private readonly List<(Func<string, bool> Match, Func<HttpRequestMessage, HttpResponseMessage> Respond)> _routes = [];
    private readonly List<RecordedRequest> _requests = [];

    internal sealed record RecordedRequest(string Url, string? IfNoneMatch);

    public IReadOnlyList<RecordedRequest> Requests
    {
        get { lock (_requests) return [.. _requests]; }
    }

    public int Count(string urlPart) => Requests.Count(r => r.Url.Contains(urlPart, StringComparison.Ordinal));

    public HttpClient CreateClient() => new(this) { BaseAddress = new Uri("https://frankfurter.invalid/v2/") };

    /// <summary>Route answering when the absolute URL contains <paramref name="urlPart"/>.</summary>
    public RoutingHttpHandler On(string urlPart, HttpStatusCode status, string body = "", string? etag = null, string mediaType = "application/json") =>
        On(url => url.Contains(urlPart, StringComparison.Ordinal), _ => Response(status, body, etag, mediaType));

    public RoutingHttpHandler On(Func<string, bool> match, Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        lock (_routes) _routes.Insert(0, (match, respond));
        return this;
    }

    public static HttpResponseMessage Response(HttpStatusCode status, string body = "", string? etag = null, string mediaType = "application/json")
    {
        var response = new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, mediaType) };
        if (etag != null) response.Headers.TryAddWithoutValidation("ETag", etag);
        return response;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        string url = request.RequestUri!.ToString();
        string? ifNoneMatch = request.Headers.IfNoneMatch.Count > 0 ? request.Headers.IfNoneMatch.ToString() : null;
        lock (_requests) _requests.Add(new RecordedRequest(url, ifNoneMatch));

        Func<HttpRequestMessage, HttpResponseMessage>? respond;
        lock (_routes) respond = _routes.FirstOrDefault(r => r.Match(url)).Respond;
        return Task.FromResult(respond?.Invoke(request) ?? Response(HttpStatusCode.NotFound));
    }
}
