using xRate.Core.Charting;
using xRate.Core.Currencies;
using xRate.Core.Settings;

namespace xRate.Core.History;

/// <summary>
/// Sparklines of a configurable trend period (app setting "Trend period"). One week keeps the dedicated 7-day path
/// (<see cref="GetSparklinesAsync(CurrencyCode, IReadOnlyCollection{CurrencyCode}, CancellationToken)"/>); 1 month,
/// 3 months and 1 year reuse the daily section of the history cache through <see cref="GetSeriesManyAsync"/>
/// (incremental download, grouped request) and are downsampled to <see cref="HistoryServiceOptions.MaxSparklinePoints"/>
/// after the points older than the start of the change are dropped (<see cref="FromTrendStart"/>).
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
            if (s?.Points is not { Count: > 0 } raw) continue;
            var points = FromTrendStart(raw, period);
            var sampled = points.Count > _options.MaxSparklinePoints
                ? SeriesSampler.Downsample(points, _options.MaxSparklinePoints)
                : points;
            result[s.Quote.Value] = ReferenceEquals(sampled, raw) ? s : new RateSeries(s.Base, s.Quote, sampled, s.IsStale);
        }
        return result;
    }

    /// <summary>
    /// Drops the points before the start point of the change (latest point on or before last date - period, as in
    /// <see cref="TrendCalculator.ComputeOver"/>): downsampling keeps the first point, so the percentage computed on
    /// the sparkline is the one of the full series.
    /// </summary>
    private static IReadOnlyList<RatePoint> FromTrendStart(IReadOnlyList<RatePoint> points, TrendPeriod period)
    {
        var limit = period.ToHistoryRange().From(points[^1].Date);
        int start = 0;
        for (int i = 0; i < points.Count && points[i].Date <= limit; i++) start = i;
        if (start == 0) return points;
        var trimmed = new RatePoint[points.Count - start];
        for (int i = 0; i < trimmed.Length; i++) trimmed[i] = points[start + i];
        return trimmed;
    }
}
