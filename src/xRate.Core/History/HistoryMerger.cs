namespace xRate.Core.History;

/// <summary>Merges downloaded points into a cached section (pure logic, no I/O).</summary>
internal static class HistoryMerger
{
    /// <summary>
    /// Returns a new section: union with <paramref name="existing"/> when the downloaded range touches the
    /// covered range, otherwise the downloaded range alone (a disjoint old range is dropped so the covered
    /// range stays contiguous). Downloaded values replace cached values of the same date (last decimals may
    /// be revised); invalid rates are ignored.
    /// </summary>
    public static HistorySection Merge(
        HistorySection? existing,
        FetchRange range,
        IReadOnlyList<RatePoint> fetched,
        DateOnly today,
        DateTimeOffset nowUtc)
    {
        bool contiguous = existing is not null
            && existing.CoveredFrom <= existing.CoveredTo
            && range.From <= existing.CoveredTo.AddDays(1)
            && range.To >= existing.CoveredFrom.AddDays(-1);

        var byDate = new SortedDictionary<DateOnly, double>();
        if (contiguous)
        {
            foreach (var p in existing!.Points)
                if (IsValid(p.Rate)) byDate[p.Date] = p.Rate;
        }
        foreach (var p in fetched)
            if (IsValid(p.Rate)) byDate[p.Date] = p.Rate;

        DateOnly coveredFrom = contiguous && existing!.CoveredFrom < range.From ? existing.CoveredFrom : range.From;
        DateOnly coveredTo = contiguous && existing!.CoveredTo > range.To ? existing.CoveredTo : range.To;

        // Only a download reaching today refreshes the tail; a head-only download keeps the previous stamp.
        DateTimeOffset fetchedAt = range.To >= today || !contiguous
            ? nowUtc
            : existing!.FetchedAtUtc;

        return new HistorySection
        {
            CoveredFrom = coveredFrom,
            CoveredTo = coveredTo,
            FetchedAtUtc = fetchedAt,
            Points = [.. byDate.Select(kv => new HistoryPointDto { Date = kv.Key, Rate = kv.Value })]
        };
    }

    /// <summary>
    /// Drops points older than <paramref name="keepFrom"/> and moves the covered range start accordingly
    /// (bounds the size of the daily file).
    /// </summary>
    public static void Trim(HistorySection section, DateOnly keepFrom)
    {
        if (section.CoveredFrom >= keepFrom) return;

        section.Points.RemoveAll(p => p.Date < keepFrom);
        section.CoveredFrom = keepFrom;
        if (section.CoveredTo < keepFrom) section.CoveredTo = keepFrom.AddDays(-1);
    }

    public static bool IsValid(double rate) => double.IsFinite(rate) && rate > 0;
}
