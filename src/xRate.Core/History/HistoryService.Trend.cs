using xRate.Core.Charting;
using xRate.Core.Currencies;
using xRate.Core.Settings;

namespace xRate.Core.History;

/// <summary>
/// Sparklines of a configurable trend period (app setting "Trend period"). One week keeps the dedicated 7-day path
/// (<see cref="GetSparklinesAsync(CurrencyCode, IReadOnlyCollection{CurrencyCode}, CancellationToken)"/>); 1 month,
/// 3 months and 1 year reuse the daily section of the history cache through <see cref="GetSeriesManyAsync"/>
/// (incremental download, grouped request) and are downsampled to <see cref="HistoryServiceOptions.MaxSparklinePoints"/>
/// (first and last points kept, so the change percentage is unaffected).
/// </summary>
public sealed partial class HistoryService
{
    public async Task<IReadOnlyDictionary<string, RateSeries>> GetSparklinesAsync(
        CurrencyCode @base, IReadOnlyCollection<CurrencyCode> quotes, TrendPeriod period, CancellationToken ct)
    {
        period = period.OrDefault();
        if (period == TrendPeriod.Week) return await GetSparklinesAsync(@base, quotes, ct).ConfigureAwait(false);

        var series = await GetSeriesManyAsync(@base, quotes, period.ToHistoryRange(), ct).ConfigureAwait(false);
        var result = new Dictionary<string, RateSeries>(StringComparer.Ordinal);
        foreach (var (_, s) in series)
        {
            if (s?.Points is not { Count: > 0 } points) continue;
            var sampled = points.Count > _options.MaxSparklinePoints
                ? SeriesSampler.Downsample(points, _options.MaxSparklinePoints)
                : points;
            result[s.Quote.Value] = ReferenceEquals(sampled, points) ? s : new RateSeries(s.Base, s.Quote, sampled, s.IsStale);
        }
        return result;
    }
}
