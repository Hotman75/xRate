namespace xRate.Core.History;

/// <summary>
/// Single source of "today" for the history (phase 11): fixed ranges (<see cref="HistoryService"/>), free ranges and
/// zoom (<see cref="HistoryRangeService"/>, <see cref="ZoomWindow"/>), historical rates and the chart ViewModels.
/// <list type="bullet">
/// <item><see cref="Today"/>: the user's local date, as the rest of the app (board, conversions, date pickers). The API
/// answers a date not published yet with no points (200 <c>[]</c>, docs/v2/api-notes.md §1.5), never an error.</item>
/// <item><see cref="LatestDate"/>: upper bound accepted for a requested date, tolerant to the UTC date (a caller or a
/// point dated by the UTC day while the local day is still the previous one).</item>
/// </list>
/// </summary>
public static class HistoryCalendar
{
    /// <summary>Today in the local time zone of <paramref name="time"/>.</summary>
    public static DateOnly Today(TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(time);
        return DateOf(time.GetUtcNow(), time);
    }

    /// <summary>Local date of <paramref name="instant"/> in the time zone of <paramref name="time"/> (one clock read per operation).</summary>
    public static DateOnly DateOf(DateTimeOffset instant, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(time);
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, time.LocalTimeZone).DateTime);
    }

    /// <summary>Latest date accepted for a request: the later of the local and the UTC dates.</summary>
    public static DateOnly LatestDate(TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(time);
        var local = Today(time);
        var utc = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
        return utc > local ? utc : local;
    }
}
