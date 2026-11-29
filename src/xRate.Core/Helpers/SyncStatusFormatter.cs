using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace xRate.Core.Helpers;

/// <summary>
/// English texts describing the "last sync" state for the UI
/// ("just now", "5 min ago", "on 27/11 at 14:05", rates date "27/11").
/// Day/month order and time format come from the given culture.
/// </summary>
public static class SyncStatusFormatter
{
    /// <summary>
    /// Relative age of <paramref name="utc"/> compared with <paramref name="nowUtc"/>:
    /// "just now" (&lt; 1 min, or in the future), "{n} min ago" (&lt; 60 min), "{n} h ago" (&lt; 24 h),
    /// otherwise "on {day/month} at {time}" in local time.
    /// </summary>
    public static string FormatRelative(DateTime utc, DateTime nowUtc, CultureInfo culture)
        => FormatRelative(utc, nowUtc, culture, TimeZoneInfo.Local);

    /// <summary>Same as <see cref="FormatRelative(DateTime, DateTime, CultureInfo)"/> with an explicit display time zone.</summary>
    internal static string FormatRelative(DateTime utc, DateTime nowUtc, CultureInfo culture, TimeZoneInfo displayZone)
    {
        ArgumentNullException.ThrowIfNull(culture);
        ArgumentNullException.ThrowIfNull(displayZone);

        DateTime when = AsUtc(utc);
        TimeSpan age = AsUtc(nowUtc) - when;

        if (age < TimeSpan.FromMinutes(1)) return "just now";
        if (age < TimeSpan.FromHours(1)) return $"{(int)age.TotalMinutes} min ago";
        if (age < TimeSpan.FromDays(1)) return $"{(int)age.TotalHours} h ago";

        DateTime local = TimeZoneInfo.ConvertTimeFromUtc(when, displayZone);
        string date = local.ToString(DayMonthPattern(culture), culture);
        string time = local.ToString(culture.DateTimeFormat.ShortTimePattern, culture);
        return $"on {date} at {time}";
    }

    /// <summary>
    /// Rates publication date: day/month in the culture's order, with the year
    /// only when it differs from the year of <paramref name="today"/>.
    /// </summary>
    public static string FormatRatesDate(DateOnly date, DateOnly today, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);

        string pattern = date.Year == today.Year
            ? DayMonthPattern(culture)
            : culture.DateTimeFormat.ShortDatePattern;
        return date.ToString(pattern, culture);
    }

    /// <summary>
    /// Numeric day/month pattern derived from the culture's short date pattern by removing the year
    /// (fr-FR "dd/MM/yyyy" → "dd/MM", en-US "M/d/yyyy" → "M/d", ja-JP "yyyy/MM/dd" → "MM/dd").
    /// </summary>
    internal static string DayMonthPattern(CultureInfo culture)
    {
        string shortDate = culture.DateTimeFormat.ShortDatePattern;

        // Year first: remove it with the separator that follows; otherwise with the separator before it.
        string pattern = Regex.IsMatch(shortDate, @"^\s*y")
            ? Regex.Replace(shortDate, @"^\s*y+[^dM]*", "")
            : Regex.Replace(shortDate, @"[^dM]*y+", "");

        pattern = pattern.Trim();
        return pattern.Contains('d') && pattern.Contains('M') ? pattern : culture.DateTimeFormat.MonthDayPattern;
    }

    private static DateTime AsUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Local => value.ToUniversalTime(),
        DateTimeKind.Unspecified => DateTime.SpecifyKind(value, DateTimeKind.Utc),
        _ => value
    };
}
