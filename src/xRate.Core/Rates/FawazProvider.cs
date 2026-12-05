using System.Net;
using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Core.Services;

namespace xRate.Core.Rates;

/// <summary>
/// fawazahmed0/exchange-api, the fallback source.
/// <list type="bullet">
/// <item>Latest rates: <c>currencies/{base}.min.json</c> on jsDelivr, then on the currency-api.pages.dev
/// mirror when jsDelivr fails (as the project README asks). Codes are lowercase in the URL.</item>
/// <item>Only codes known to the app are returned (<see cref="CurrencyService.IsValidCurrencyCode"/>).</item>
/// <item>Series: <b>not supported</b>, <see cref="GetSeriesAsync"/> returns null. The API publishes one
/// package per day (one request per date and per base, only since 2024-03-02): unfit for charts.</item>
/// <item>Currencies: <b>not supported</b>, <see cref="GetCurrenciesAsync"/> returns null. Its list has no
/// type nor symbol and about 140 codes unknown to Frankfurter: never use it as a catalog.</item>
/// </list>
/// Never throws, except <see cref="OperationCanceledException"/> when <c>ct</c> is cancelled.
/// </summary>
public sealed class FawazProvider : IDetailedRateProvider
{
    internal static readonly Uri DefaultPrimaryBase = new("https://cdn.jsdelivr.net/npm/@fawazahmed0/currency-api@latest/v1/");
    internal static readonly Uri DefaultMirrorBase = new("https://latest.currency-api.pages.dev/v1/");
    internal static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(8);

    private static readonly HttpClient _defaultHttpClient = ProviderHttpClient.Create();

    private readonly HttpClient _httpClient;
    private readonly TimeProvider _timeProvider;
    private readonly Uri[] _bases;

    public FawazProvider() : this(null, null)
    {
    }

    /// <summary>Injectable client, clock and base URLs (jsDelivr then mirror), for tests.</summary>
    internal FawazProvider(HttpClient? httpClient, TimeProvider? timeProvider, Uri? primaryBase = null, Uri? mirrorBase = null)
    {
        _httpClient = httpClient ?? _defaultHttpClient;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _bases = [primaryBase ?? DefaultPrimaryBase, mirrorBase ?? DefaultMirrorBase];
    }

    public string Name => RateSourceNames.Fawaz;

    public async Task<RateSnapshot?> GetLatestAsync(CurrencyCode @base, IReadOnlyCollection<CurrencyCode>? quotes, CancellationToken ct) =>
        (await TryGetLatestAsync(@base, quotes, ct).ConfigureAwait(false)).Value;

    /// <summary>Not supported (see the class remarks): always null.</summary>
    public Task<RateSeries?> GetSeriesAsync(CurrencyCode @base, CurrencyCode quote, DateOnly from, DateOnly to, SeriesGrouping grouping, CancellationToken ct) =>
        Task.FromResult<RateSeries?>(null);

    /// <summary>Not supported (see the class remarks): always null.</summary>
    public Task<IReadOnlyList<CurrencyInfo>?> GetCurrenciesAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<CurrencyInfo>?>(null);

    async Task<ProviderResult<RateSnapshot>> IDetailedRateProvider.TryGetLatestAsync(CurrencyCode @base, IReadOnlyCollection<CurrencyCode>? quotes, CancellationToken ct) =>
        await TryGetLatestAsync(@base, quotes, ct).ConfigureAwait(false);

    Task<ProviderResult<RateSeries>> IDetailedRateProvider.TryGetSeriesAsync(CurrencyCode @base, CurrencyCode quote, DateOnly from, DateOnly to, SeriesGrouping grouping, CancellationToken ct) =>
        Task.FromResult(ProviderResult<RateSeries>.NoData);

    Task<ProviderResult<IReadOnlyList<CurrencyInfo>>> IDetailedRateProvider.TryGetCurrenciesAsync(CancellationToken ct) =>
        Task.FromResult(ProviderResult<IReadOnlyList<CurrencyInfo>>.NoData);

    internal async Task<ProviderResult<RateSnapshot>> TryGetLatestAsync(CurrencyCode @base, IReadOnlyCollection<CurrencyCode>? quotes, CancellationToken ct)
    {
        if (!CurrencyService.IsValidCurrencyCode(@base.Value)) return ProviderResult<RateSnapshot>.NoData;

        string endpoint = $"currencies/{@base.Value.ToLowerInvariant()}.min.json";
        bool allNotFound = true;
        foreach (var baseUri in _bases)
        {
            var (body, status) = await DownloadAsync(new Uri(baseUri, endpoint), ct).ConfigureAwait(false);
            if (status != HttpStatusCode.NotFound) allNotFound = false;
            if (body is null) continue;

            var parsed = FawazResponseParser.Parse(body, @base, quotes);
            if (parsed is not { } result)
            {
                allNotFound = false;
                continue;
            }
            if (result.Rates.Count == 0 || (result.Rates.Count == 1 && result.Rates.ContainsKey(@base.Value) && quotes is null))
                return ProviderResult<RateSnapshot>.NoData;

            return ProviderResult<RateSnapshot>.Ok(new RateSnapshot(
                @base, result.Rates, RatesDateGuard.ClampToToday(result.Date, _timeProvider), _timeProvider.GetUtcNow().UtcDateTime, Name));
        }

        // 404 on both hosts (text/plain on jsDelivr, empty on pages.dev): unknown base, not an outage.
        return allNotFound ? ProviderResult<RateSnapshot>.NoData : ProviderResult<RateSnapshot>.Unavailable;
    }

    /// <summary>Body of a 200 response, or null with the status (0 on network error or timeout).</summary>
    private async Task<(string? Body, HttpStatusCode Status)> DownloadAsync(Uri url, CancellationToken ct)
    {
        try
        {
            using var cts = HttpTimeout.Linked(RequestTimeout, ct);
            using var response = await _httpClient.GetAsync(url, cts.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) return (null, response.StatusCode);

            return (await response.Content.ReadAsStringAsync(cts.Token).ConfigureAwait(false), response.StatusCode);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"fawazahmed0: {url} failed: {ex.Message}");
            return (null, 0);
        }
    }
}
