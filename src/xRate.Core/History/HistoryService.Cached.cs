using xRate.Core.Currencies;

namespace xRate.Core.History;

/// <summary>Cache-only sparklines (<see cref="IHistoryCacheReader"/>): the daily section of each cached file, no download.</summary>
public sealed partial class HistoryService : IHistoryCacheReader
{
    public IReadOnlyDictionary<string, RateSeries> ReadCachedSparklines(CurrencyCode @base, IReadOnlyCollection<CurrencyCode> quotes)
    {
        var result = new Dictionary<string, RateSeries>(StringComparer.Ordinal);
        if (@base.IsEmpty || quotes is null) return result;

        try
        {
            var now = _time.GetUtcNow();
            var today = Today(now);
            var displayFrom = HistoryRange.Week.From(today);
            var requestFrom = today.AddDays(-SparklineRequestDays);

            foreach (CurrencyCode quote in quotes.Where(q => !q.IsEmpty && q != @base).Distinct())
            {
                if (_store.Load(@base, quote)?.Daily is not { } section) continue;
                var points = HistorySlicer.Slice(section.Points, displayFrom);
                if (points.Count == 0) continue;
                bool stale = !HistoryFetchPlanner.Covers(section, requestFrom, today, now, _options.RefreshInterval);
                result[quote.Value] = new RateSeries(@base, quote, points, stale);
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"HistoryService: cached sparklines of {@base} failed: {ex.Message}");
        }
        return result;
    }
}
