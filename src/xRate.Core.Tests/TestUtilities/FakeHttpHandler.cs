using System.Net;
using System.Text;

namespace xRate.Core.Tests.TestUtilities;

/// <summary>
/// Gestionnaire HTTP factice : aucune requête ne sort de la machine.
/// Renvoie une réponse configurable et compte les appels.
/// </summary>
internal sealed class FakeHttpHandler : HttpMessageHandler
{
    private int _callCount;

    public HttpStatusCode StatusCode { get; set; } = HttpStatusCode.OK;
    public string Body { get; set; } = "[]";

    /// <summary>Bloque la réponse jusqu'à ce que la tâche soit terminée (tests de concurrence).</summary>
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
