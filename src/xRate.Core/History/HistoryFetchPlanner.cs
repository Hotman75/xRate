using xRate.Core.Rates;

namespace xRate.Core.History;

/// <summary>
/// Decides which dates are missing from a cached section (pure logic, no I/O).
/// <list type="bullet">
/// <item>Head: the requested start is earlier than the covered range → download it (past data is immutable).</item>
/// <item>Tail: a new day began or the last refresh is older than the refresh interval → download from the
/// day after the last known point. Series stop the day before (api-notes §1.5.3) and some currencies are
/// published a day late, so the tail starts after the last point, but never more than
/// <see cref="MaxTailRecheckDays"/> days before the end of the covered range (a currency that stopped
/// publishing, or a weekend gap, does not trigger long downloads).</item>
/// <item>Monthly: the tail restarts at the bucket of the last point (the current month is partial).</item>
/// </list>
/// At most one range is returned: the whole request when both head and tail are missing.
/// </summary>
internal static class HistoryFetchPlanner
{
    /// <summary>Covered days checked again at most when the last point lags behind (late publications).</summary>
    public const int MaxTailRecheckDays = 3;

    /// <summary>Clock skew tolerated on <see cref="HistorySection.FetchedAtUtc"/> stamps in the future.</summary>
    public static readonly TimeSpan FutureTolerance = TimeSpan.FromMinutes(5);

    /// <summary>Range to download, or null when the cache already covers the request and is fresh.</summary>
    public static FetchRange? Plan(
        HistorySection? section,
        DateOnly from,
        DateOnly today,
        DateTimeOffset nowUtc,
        TimeSpan refreshInterval,
        SeriesGrouping grouping)
    {
        if (section is null || section.CoveredFrom > section.CoveredTo) return new FetchRange(from, today);

        bool headMissing = from < section.CoveredFrom;
        bool tailDue = !IsFresh(section, today, nowUtc, refreshInterval);

        if (headMissing && tailDue) return new FetchRange(from, today);
        if (headMissing) return new FetchRange(from, section.CoveredFrom.AddDays(-1));
        if (!tailDue) return null;

        DateOnly tailStart = grouping == SeriesGrouping.Month
            ? MonthlyTailStart(section)
            : DailyTailStart(section);
        if (tailStart > today) tailStart = today;
        if (tailStart < from) tailStart = from;
        return new FetchRange(tailStart, today);
    }

    /// <summary>True when the section covers <paramref name="from"/>..today and was refreshed recently.</summary>
    public static bool Covers(HistorySection? section, DateOnly from, DateOnly today, DateTimeOffset nowUtc, TimeSpan refreshInterval) =>
        section is not null
        && section.CoveredFrom <= from
        && IsFresh(section, today, nowUtc, refreshInterval);

    private static bool IsFresh(HistorySection section, DateOnly today, DateTimeOffset nowUtc, TimeSpan refreshInterval) =>
        section.CoveredTo >= today && IsRecent(nowUtc - section.FetchedAtUtc, refreshInterval);

    /// <summary>
    /// Age of the last refresh within the interval. A refresh stamped in the future beyond
    /// <see cref="FutureTolerance"/> (clock moved back) is stale, as in CurrencyService.IsFresh.
    /// </summary>
    private static bool IsRecent(TimeSpan age, TimeSpan refreshInterval) =>
        age >= -FutureTolerance && age < refreshInterval;

    private static DateOnly DailyTailStart(HistorySection section)
    {
        DateOnly afterCovered = section.CoveredTo.AddDays(1);
        DateOnly earliest = section.CoveredTo.AddDays(-(MaxTailRecheckDays - 1));
        if (earliest < section.CoveredFrom) earliest = section.CoveredFrom;

        DateOnly start = section.LastPointDate is { } last ? last.AddDays(1) : earliest;
        if (start < earliest) start = earliest;
        if (start > afterCovered) start = afterCovered;
        return start;
    }

    private static DateOnly MonthlyTailStart(HistorySection section)
    {
        DateOnly anchor = section.LastPointDate is { } last && last < section.CoveredTo ? last : section.CoveredTo;
        return new DateOnly(anchor.Year, anchor.Month, 1);
    }
}
