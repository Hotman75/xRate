using xRate.Core.Currencies;
using xRate.Core.History;

namespace xRate.Core.Rates;

/// <summary>
/// Frankfurter first, fawazahmed0 only when Frankfurter is down.
/// <list type="bullet">
/// <item>Fallback only on an outage (timeout, 5xx, 429, invalid body) <b>and</b> when the network is present:
/// offline, or "no data" (unknown code, empty range), returns the primary result as is.</item>
/// <item>After an outage, the fallback is used directly; Frankfurter is tried again after
/// <see cref="PrimaryRetryDelay"/> (15 min), or earlier if the fallback fails too.</item>
/// <item>Only latest rates fail over: series and catalog always come from the primary, and their
/// outages never mark it down (fawazahmed0 provides neither).</item>
/// <item>Grouped series (<see cref="IMultiSeriesProvider"/>) are relayed to the primary when it implements them and
/// is up; a grouped failure returns null (the caller falls back to one request per pair) and never marks it down.</item>
/// <item>The effective source is in <see cref="RateSnapshot.Source"/> and <see cref="Name"/> (last success).</item>
/// </list>
/// Thread-safe. Never throws, except <see cref="OperationCanceledException"/> when <c>ct</c> is cancelled.
/// </summary>
public sealed class FailoverRateProvider : IDetailedRateProvider, IMultiSeriesProvider
{
    /// <summary>Delay before trying the primary source again after an outage.</summary>
    public static readonly TimeSpan PrimaryRetryDelay = TimeSpan.FromMinutes(15);

    private readonly IDetailedRateProvider _primary;
    private readonly IDetailedRateProvider _fallback;
    private readonly Func<bool> _isInternetAvailable;
    private readonly TimeProvider _timeProvider;

    // UTC ticks before which the primary source is considered down (0 = up).
    private long _primaryDownUntilTicks;
    private volatile string _effectiveSource;

    /// <summary>Frankfurter then fawazahmed0, with the Windows network status.</summary>
    public FailoverRateProvider() : this(new FrankfurterProvider(), new FawazProvider(), null, null)
    {
    }

    /// <summary>Injectable sources, network check and clock (null: Windows network status, system clock).</summary>
    internal FailoverRateProvider(
        IDetailedRateProvider primary,
        IDetailedRateProvider fallback,
        Func<bool>? isInternetAvailable,
        TimeProvider? timeProvider)
    {
        _primary = primary;
        _fallback = fallback;
        _isInternetAvailable = isInternetAvailable ?? NetworkStatus.IsInternetAvailable;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _effectiveSource = primary.Name;
    }

    /// <summary>Name of the source that produced the last latest rates (primary name until then).</summary>
    public string Name => _effectiveSource;

    /// <summary>True while the primary source is considered down (fallback used directly).</summary>
    public bool IsPrimaryDown => UtcNowTicks < Interlocked.Read(ref _primaryDownUntilTicks);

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

    internal Task<ProviderResult<RateSnapshot>> TryGetLatestAsync(CurrencyCode @base, IReadOnlyCollection<CurrencyCode>? quotes, CancellationToken ct) =>
        RunAsync(p => p.TryGetLatestAsync(@base, quotes, ct), s => s.Source);

    /// <summary>
    /// Series come from the primary only and never mark it down: the fallback has no series,
    /// and a series outage must not divert the latest rates to it.
    /// </summary>
    internal Task<ProviderResult<RateSeries>> TryGetSeriesAsync(CurrencyCode @base, CurrencyCode quote, DateOnly from, DateOnly to, SeriesGrouping grouping, CancellationToken ct) =>
        _primary.TryGetSeriesAsync(@base, quote, from, to, grouping, ct);

    /// <summary>
    /// Grouped series from the primary only, and only while it is up and implements <see cref="IMultiSeriesProvider"/>;
    /// null otherwise or on failure (never marks it down: the caller falls back to one request per pair).
    /// </summary>
    public async Task<IReadOnlyDictionary<string, RateSeries>?> GetMultiSeriesAsync(
        CurrencyCode @base, IReadOnlyCollection<CurrencyCode> quotes, DateOnly from, DateOnly to, SeriesGrouping grouping, CancellationToken ct)
    {
        if (IsPrimaryDown || _primary is not IMultiSeriesProvider multi) return null;
        try
        {
            return await multi.GetMultiSeriesAsync(@base, quotes, from, to, grouping, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failover: grouped series {@base} failed: {ex.Message}");
            return null;
        }
    }

    /// <summary>Catalog from the primary only, never marking it down (the fallback has no usable catalog).</summary>
    internal Task<ProviderResult<IReadOnlyList<CurrencyInfo>>> TryGetCurrenciesAsync(CancellationToken ct) =>
        _primary.TryGetCurrenciesAsync(ct);

    private async Task<ProviderResult<T>> RunAsync<T>(
        Func<IDetailedRateProvider, Task<ProviderResult<T>>> call, Func<T, string>? sourceOf) where T : class
    {
        if (!IsPrimaryDown)
        {
            var primary = await call(_primary).ConfigureAwait(false);
            if (primary.Status != ProviderStatus.Unavailable) return Succeeded(primary, _primary, sourceOf);

            // No network: not an outage of the source, the fallback would fail too.
            if (!_isInternetAvailable()) return primary;

            Interlocked.Exchange(ref _primaryDownUntilTicks, (UtcNow + PrimaryRetryDelay).Ticks);
            return Succeeded(await call(_fallback).ConfigureAwait(false), _fallback, sourceOf);
        }

        var fallback = await call(_fallback).ConfigureAwait(false);
        if (fallback.Status != ProviderStatus.Unavailable) return Succeeded(fallback, _fallback, sourceOf);

        // Fallback down as well: maybe the primary is back already.
        var retry = await call(_primary).ConfigureAwait(false);
        if (retry.Status == ProviderStatus.Unavailable) return retry;

        Interlocked.Exchange(ref _primaryDownUntilTicks, 0);
        return Succeeded(retry, _primary, sourceOf);
    }

    private ProviderResult<T> Succeeded<T>(ProviderResult<T> result, IDetailedRateProvider provider, Func<T, string>? sourceOf) where T : class
    {
        // Only latest rates (sourceOf != null) define the effective source shown to the user.
        if (sourceOf is not null && result.Status == ProviderStatus.Ok && result.Value is { } value)
            _effectiveSource = sourceOf(value) is { Length: > 0 } source ? source : provider.Name;
        return result;
    }

    private DateTime UtcNow => _timeProvider.GetUtcNow().UtcDateTime;

    private long UtcNowTicks => UtcNow.Ticks;
}
