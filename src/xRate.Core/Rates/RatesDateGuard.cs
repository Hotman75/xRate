using xRate.Core.History;

namespace xRate.Core.Rates;

/// <summary>
/// Keeps a rates publication date from being later than the user's local date.
/// Some central banks behind Frankfurter v2 (e.g. Bank of Russia, National Bank of Ukraine) publish the rate
/// that takes effect on the next day, dated tomorrow; fawazahmed0 dates its daily file by the UTC day. Shown
/// as is, "Rates from" would read tomorrow's date in the evening.
/// </summary>
public static class RatesDateGuard
{
    /// <summary><paramref name="date"/>, or <paramref name="today"/> when it is later; null stays null.</summary>
    public static DateOnly? Clamp(DateOnly? date, DateOnly today) =>
        date is { } d && d > today ? today : date;

    /// <summary><paramref name="date"/>, or <paramref name="today"/> when it is later.</summary>
    public static DateOnly Clamp(DateOnly date, DateOnly today) => date > today ? today : date;

    /// <summary><paramref name="date"/> clamped to the local date of <paramref name="time"/>.</summary>
    public static DateOnly? ClampToToday(DateOnly? date, TimeProvider time) =>
        date is null ? null : Clamp(date, HistoryCalendar.Today(time));
}
