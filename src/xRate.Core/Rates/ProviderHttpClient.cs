namespace xRate.Core.Rates;

/// <summary>
/// Shared settings of the providers' HttpClients: no client-wide timeout (each request has its own,
/// see <see cref="HttpTimeout"/>) and a bounded response size.
/// </summary>
internal static class ProviderHttpClient
{
    /// <summary>
    /// Largest response body read (2 MB). The biggest real answer (5-year daily series of one pair)
    /// is about 150 KB; beyond the limit the read fails and the request counts as an outage.
    /// </summary>
    public const long MaxResponseBytes = 2 * 1024 * 1024;

    /// <summary>Client with <see cref="MaxResponseBytes"/>, an infinite timeout and an optional base address / handler.</summary>
    public static HttpClient Create(Uri? baseAddress = null, HttpMessageHandler? handler = null)
    {
        var client = handler is null ? new HttpClient() : new HttpClient(handler);
        client.Timeout = Timeout.InfiniteTimeSpan;
        client.MaxResponseContentBufferSize = MaxResponseBytes;
        if (baseAddress is not null) client.BaseAddress = baseAddress;
        return client;
    }
}
