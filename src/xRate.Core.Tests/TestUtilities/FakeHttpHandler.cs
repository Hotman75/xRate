using System.Net;
using System.Text;

namespace xRate.Core.Tests.TestUtilities;

/// <summary>
/// Fake HTTP handler: no request leaves the machine.
/// Returns a configurable response and counts the calls.
/// </summary>
internal sealed class FakeHttpHandler : HttpMessageHandler
{
    private int _callCount;

    public HttpStatusCode StatusCode { get; set; } = HttpStatusCode.OK;
    public string Body { get; set; } = "[]";

    /// <summary>Blocks the response until the task completes (concurrency tests).</summary>
    public Task? Gate { get; set; }

    public int CallCount => Volatile.Read(ref _callCount);

    public HttpClient CreateClient() => new(this) { BaseAddress = new Uri("https://example.invalid/v2/") };

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _callCount);
        if (Gate != null) await Gate.WaitAsync(cancellationToken);

        return new HttpResponseMessage(StatusCode)
        {
            Content = new StringContent(Body, Encoding.UTF8, "application/json")
        };
    }
}
