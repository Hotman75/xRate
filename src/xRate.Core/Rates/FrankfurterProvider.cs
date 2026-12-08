using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Core.Models;
using xRate.Core.Services;

namespace xRate.Core.Rates;

/// <summary>
/// Frankfurter v2 (api.frankfurter.dev), the main source.
/// <list type="bullet">
/// <item>Codes are checked with <see cref="CurrencyService.IsValidCurrencyCode"/> before being sent; if the API
/// still rejects a quote (422 <c>invalid currency: X</c>), the request is retried without it.</item>
/// <item><c>[]</c> (inverted or future range) means "no data", not an error.</item>
/// <item>Series keep a first point dated before <c>from</c>; a daily series that stops the day before
/// <c>to</c> is completed with the latest rate.</item>
/// <item>ETag / <c>If-None-Match</c>: a 304 reuses the previous body.</item>
/// <item>Grouped series (<see cref="IMultiSeriesProvider"/>, FrankfurterProvider.MultiSeries.cs): one request for
/// several quotes of one base.</item>
/// <item>Timeout per request: 8 s for latest rates, longer for series (a weekly 5-year series takes about 6 s).</item>
/// </list>
/// Never throws, except <see cref="OperationCanceledException"/> when <c>ct</c> is cancelled.
/// </summary>
public sealed partial class FrankfurterProvider : IDetailedRateProvider, IMultiSeriesProvider
{
    internal static readonly TimeSpan LatestTimeout = TimeSpan.FromSeconds(8);
    internal static readonly TimeSpan SeriesTimeout = TimeSpan.FromSeconds(15);
    internal static readonly TimeSpan WeeklySeriesTimeout = TimeSpan.FromSeconds(30);
    internal static readonly TimeSpan CurrenciesTimeout = TimeSpan.FromSeconds(15);

    /// <summary>Maximum number of retries after a 422 naming an unknown quote.</summary>
    internal const int MaxInvalidCodeRetries = 5;

    // No client-wide timeout: each request has its own (see the constants above). Bounded body size.
    private static readonly HttpClient _defaultHttpClient = ProviderHttpClient.Create(new Uri("https://api.frankfurter.dev/v2/"));

    private readonly HttpClient _httpClient;
    private readonly TimeProvider _timeProvider;
    private readonly EtagCache _etags = new();

    public FrankfurterProvider() : this(null, null)
    {
    }

    /// <summary>Injectable client (its BaseAddress must point to the v2 API) and clock, for tests.</summary>
    internal FrankfurterProvider(HttpClient? httpClient, TimeProvider? timeProvider)
    {
        _httpClient = httpClient ?? _defaultHttpClient;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public string Name => RateSourceNames.Frankfurter;

    public async Task<RateSnapshot?> GetLatestAsync(CurrencyCode @base, IReadOnlyCollection<CurrencyCode>? quotes, CancellationToken ct) =>
        (await TryGetLatestAsync(@base, quotes, ct).ConfigureAwait(false)).Value;

    public async Task<RateSeries?> GetSeriesAsync(CurrencyCode @base, CurrencyCode quote, DateOnly from, DateOnly to, SeriesGrouping grouping, CancellationToken ct) =>
        (await TryGetSeriesAsync(@base, quote, from, to, grouping, ct).ConfigureAwait(false)).Value;

    public async Task<IReadOnlyList<CurrencyInfo>?> GetCurrenciesAsync(CancellationToken ct) =>
        (await TryGetCurrenciesAsync(ct).ConfigureAwait(false)).Value;

    async Task<ProviderResult<RateSnapshot>> IDetailedRateProvider.TryGetLatestAsync(CurrencyCode @base, IReadOnlyCollection<CurrencyCode>? quotes, CancellationToken ct) =>
        await TryGetLatestAsync(@base, quotes, ct).ConfigureAwait(false);

    async Task<ProviderResult<RateSeries>> IDetailedRateProvider.TryGetSeriesAsync(CurrencyCode @base, CurrencyCode quote, DateOnly from, DateOnly to, SeriesGrouping grouping, CancellationToken ct) =>
        await TryGetSeriesAsync(@base, quote, from, to, grouping, ct).ConfigureAwait(false);

    async Task<ProviderResult<IReadOnlyList<CurrencyInfo>>> IDetailedRateProvider.TryGetCurrenciesAsync(CancellationToken ct) =>
        await TryGetCurrenciesAsync(ct).ConfigureAwait(false);

    internal async Task<ProviderResult<RateSnapshot>> TryGetLatestAsync(CurrencyCode @base, IReadOnlyCollection<CurrencyCode>? quotes, CancellationToken ct)
    {
        if (!CurrencyService.IsValidCurrencyCode(@base.Value)) return ProviderResult<RateSnapshot>.NoData;

        List<string>? remaining = null;
        bool includeIdentity = false;
        if (quotes is not null)
        {
            remaining = [];
            foreach (var quote in quotes)
            {
                if (quote.Value == @base.Value) includeIdentity = true;
                else if (CurrencyService.IsValidCurrencyCode(quote.Value) && !remaining.Contains(quote.Value)) remaining.Add(quote.Value);
            }
            remaining.Sort(StringComparer.Ordinal);
        }

        for (int attempt = 0; ; attempt++)
        {
            if (remaining is { Count: 0 }) return IdentityOnly(@base, includeIdentity);

            var response = await GetRatesAsync(FrankfurterQuery.Latest(@base, remaining), LatestTimeout, isLatest: true, ct).ConfigureAwait(false);
            if (response.Status == ProviderStatus.Ok)
            {
                var snapshot = CreateSnapshot(@base, response.Rows!, includeIdentity);
                return snapshot.Rates.Count > (includeIdentity ? 1 : 0)
                    ? ProviderResult<RateSnapshot>.Ok(snapshot)
                    : ProviderResult<RateSnapshot>.NoData;
            }
            if (response.Status == ProviderStatus.Unavailable) return ProviderResult<RateSnapshot>.Unavailable;

            // 422 naming one of the quotes: retry without it (one unknown code fails the whole request).
            if (remaining is null || attempt >= MaxInvalidCodeRetries
                || response.InvalidCode is not { } invalid || !remaining.Remove(invalid))
            {
                return ProviderResult<RateSnapshot>.NoData;
            }
        }
    }

    internal async Task<ProviderResult<RateSeries>> TryGetSeriesAsync(CurrencyCode @base, CurrencyCode quote, DateOnly from, DateOnly to, SeriesGrouping grouping, CancellationToken ct)
    {
        // Inverted range: the API answers 200 [], no need to ask.
        if (from > to || !CurrencyService.IsValidCurrencyCode(@base.Value) || !CurrencyService.IsValidCurrencyCode(quote.Value))
            return ProviderResult<RateSeries>.NoData;

        var timeout = grouping == SeriesGrouping.Week ? WeeklySeriesTimeout : SeriesTimeout;
        var response = await GetRatesAsync(FrankfurterQuery.Series(@base, quote, from, to, grouping), timeout, isLatest: false, ct).ConfigureAwait(false);
        if (response.Status != ProviderStatus.Ok) return new ProviderResult<RateSeries>(null, response.Status);

        // No strict "date >= from" filter: the first point may be dated before from (carried value, week start).
        var byDate = new SortedDictionary<DateOnly, double>();
        AddPoints(byDate, response.Rows!, quote, after: DateOnly.MinValue, to);
        if (byDate.Count == 0) return ProviderResult<RateSeries>.NoData;

        if (grouping == SeriesGrouping.Day) await CompleteWithLatestAsync(@base, quote, to, byDate, ct).ConfigureAwait(false);

        var points = byDate.Select(p => new RatePoint(p.Key, p.Value)).ToArray();
        return ProviderResult<RateSeries>.Ok(new RateSeries(@base, quote, points, IsStale: false));
    }

    internal async Task<ProviderResult<IReadOnlyList<CurrencyInfo>>> TryGetCurrenciesAsync(CancellationToken ct)
    {
        try
        {
            using var cts = HttpTimeout.Linked(CurrenciesTimeout, ct);
            using var response = await _httpClient.GetAsync(FrankfurterQuery.Currencies, cts.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) return new(null, Classify(response.StatusCode));

            string json = await response.Content.ReadAsStringAsync(cts.Token).ConfigureAwait(false);
            var currencies = CatalogBuilder.FromApi(JsonSerializer.Deserialize(json, CatalogJsonContext.Default.FrankfurterCurrencyDtoArray));
            return currencies.Count > 0
                ? ProviderResult<IReadOnlyList<CurrencyInfo>>.Ok(currencies)
                : ProviderResult<IReadOnlyList<CurrencyInfo>>.NoData;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Frankfurter: currencies failed: {ex.Message}");
            return ProviderResult<IReadOnlyList<CurrencyInfo>>.Unavailable;
        }
    }

    /// <summary>
    /// A daily series stops the day before today while /rates already has today's rate:
    /// add the latest rate as last point when it is newer and within the range. Best effort.
    /// </summary>
    private async Task CompleteWithLatestAsync(CurrencyCode @base, CurrencyCode quote, DateOnly to, SortedDictionary<DateOnly, double> byDate, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime);
        var last = byDate.Keys.Last();
        if (last >= to || to < today.AddDays(-1)) return;

        var latest = await GetRatesAsync(FrankfurterQuery.Latest(@base, [quote.Value]), LatestTimeout, isLatest: true, ct).ConfigureAwait(false);
        if (latest.Status == ProviderStatus.Ok) AddPoints(byDate, latest.Rows!, quote, after: last, to);
    }

    private static void AddPoints(SortedDictionary<DateOnly, double> byDate, RateResponse[] rows, CurrencyCode quote, DateOnly after, DateOnly to)
    {
        foreach (var row in rows)
        {
            if (!string.Equals(row.Quote?.Trim(), quote.Value, StringComparison.OrdinalIgnoreCase)) continue;
            if (IsValidRate(row.Rate) && FrankfurterQuery.TryParseDate(row.Date, out var date) && date > after && date <= to)
                byDate[date] = row.Rate;
        }
    }

    private ProviderResult<RateSnapshot> IdentityOnly(CurrencyCode @base, bool includeIdentity) =>
        includeIdentity
            ? ProviderResult<RateSnapshot>.Ok(CreateSnapshot(@base, [], includeIdentity: true))
            : ProviderResult<RateSnapshot>.NoData;

    private RateSnapshot CreateSnapshot(CurrencyCode @base, RateResponse[] rows, bool includeIdentity)
    {
        var rates = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        DateOnly? latest = null;
        foreach (var row in rows)
        {
            if (string.IsNullOrWhiteSpace(row.Quote) || !IsValidRate(row.Rate)) continue;
            rates[row.Quote.Trim().ToUpperInvariant()] = row.Rate;
            if (FrankfurterQuery.TryParseDate(row.Date, out var date) && (latest is null || date > latest)) latest = date;
        }
        if (includeIdentity) rates[@base.Value] = 1.0;

        // Some sources date a rate published in advance by the day it takes effect (tomorrow).
        return new RateSnapshot(@base, rates, RatesDateGuard.ClampToToday(latest, _timeProvider), _timeProvider.GetUtcNow().UtcDateTime, Name);
    }

    /// <summary>
    /// Outcome of a /rates request: rows, or the code named by a 422. <c>IsEmpty</c>: the API answered 200 <c>[]</c>
    /// (no data, not an error).
    /// </summary>
    private readonly record struct RatesResponse(RateResponse[]? Rows, ProviderStatus Status, string? InvalidCode = null, bool IsEmpty = false);

    /// <param name="isLatest">Latest rates: any HTTP error except 422 is an outage (<see cref="ClassifyLatest"/>).</param>
    private async Task<RatesResponse> GetRatesAsync(string url, TimeSpan timeout, bool isLatest, CancellationToken ct)
    {
        try
        {
            using var cts = HttpTimeout.Linked(timeout, ct);
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            bool hasCached = _etags.TryGet(url, out var cached);
            if (hasCached && EntityTagHeaderValue.TryParse(cached.ETag, out var etag)) request.Headers.IfNoneMatch.Add(etag);

            using var response = await _httpClient.SendAsync(request, cts.Token).ConfigureAwait(false);

            if (response.StatusCode == HttpStatusCode.NotModified)
                return hasCached ? new(cached.Body, ProviderStatus.Ok) : new(null, ProviderStatus.Unavailable);

            if (response.StatusCode == HttpStatusCode.UnprocessableEntity)
            {
                string errorJson = await response.Content.ReadAsStringAsync(cts.Token).ConfigureAwait(false);
                return new(null, ProviderStatus.NoData, FrankfurterQuery.InvalidCurrency(TryReadErrorMessage(errorJson)));
            }

            if (!response.IsSuccessStatusCode)
                return new(null, isLatest ? ClassifyLatest(response.StatusCode) : Classify(response.StatusCode));

            string json = await response.Content.ReadAsStringAsync(cts.Token).ConfigureAwait(false);
            var rows = JsonSerializer.Deserialize(json, ProviderJsonContext.Default.RateResponseArray);
            if (rows is null) return new(null, ProviderStatus.Unavailable);
            if (rows.Length == 0) return new(null, ProviderStatus.NoData, IsEmpty: true);

            _etags.Store(url, response.Headers.ETag?.ToString(), rows);
            return new(rows, ProviderStatus.Ok);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Timeout, network error, invalid JSON.
            System.Diagnostics.Debug.WriteLine($"Frankfurter: {url} failed: {ex.Message}");
            return new(null, ProviderStatus.Unavailable);
        }
    }

    private static string? TryReadErrorMessage(string json)
    {
        try
        {
            return JsonSerializer.Deserialize(json, ProviderJsonContext.Default.FrankfurterErrorDto)?.Message;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>408, 429, 5xx and unexpected codes: source down (fallback). Other 4xx: no data for this request.</summary>
    internal static ProviderStatus Classify(HttpStatusCode code)
    {
        int value = (int)code;
        bool clientError = value is >= 400 and < 500
            && code is not (HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests);
        return clientError ? ProviderStatus.NoData : ProviderStatus.Unavailable;
    }

    /// <summary>
    /// Latest rates: only 422 (unknown code, handled before) means "no data"; any other error status,
    /// 401/403/404 included (blocked or moved API), is an outage that triggers the fallback.
    /// </summary>
    internal static ProviderStatus ClassifyLatest(HttpStatusCode code) =>
        code == HttpStatusCode.UnprocessableEntity ? ProviderStatus.NoData : ProviderStatus.Unavailable;

    private static bool IsValidRate(double rate) => double.IsFinite(rate) && rate > 0;
}
