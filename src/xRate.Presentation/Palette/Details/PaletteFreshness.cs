using System.Globalization;
using xRate.Core.Helpers;
using xRate.Core.Models;
using xRate.Core.Text;

namespace xRate.Presentation.Palette.Details;

/// <summary>
/// Freshness of shown rates, as the former subtitle suffix without its leading separator: "Rates from 27/11 · 12 min ago",
/// or "synced 12 min ago" when the rates date is unknown. Pure.
/// </summary>
public static class PaletteFreshness
{
    /// <summary>Freshness text of <paramref name="sync"/>; empty for an identity result or when nothing is known.</summary>
    public static string Describe(ConversionResult? sync, DateTime nowUtc, DateOnly today, CultureInfo culture, ISyncTexts texts)
    {
        ArgumentNullException.ThrowIfNull(culture);
        ArgumentNullException.ThrowIfNull(texts);
        if (sync is null || sync.Source == RateSource.Identity) return string.Empty;

        var parts = new List<string>(2);
        if (sync.RatesDate is { } ratesDate)
        {
            parts.Add(texts.RatesFrom(SyncStatusFormatter.FormatRatesDate(ratesDate, today, culture)));
        }

        if (sync.FetchedAtUtc is { } fetchedAtUtc)
        {
            string relative = SyncStatusFormatter.FormatRelative(fetchedAtUtc, nowUtc, culture, texts);
            parts.Add(sync.RatesDate.HasValue ? relative : texts.Synced(relative, capitalized: false));
        }

        return string.Join(texts.Separator, parts);
    }

    /// <summary>
    /// Status word of <paramref name="sync"/> worth a warning tag: Offline, Update failed, or <paramref name="outOfDate"/>
    /// when the rates are stale; null when the rates are fresh, of an identity pair or unknown.
    /// </summary>
    public static string? WarningOf(ConversionResult? sync, DateTime nowUtc, ISyncTexts texts, string outOfDate)
    {
        ArgumentNullException.ThrowIfNull(texts);
        if (sync is null || sync.Source == RateSource.Identity) return null;
        return sync.Status switch
        {
            SyncStatus.Offline => texts.Offline,
            SyncStatus.Error => texts.UpdateFailed,
            _ => sync.FetchedAtUtc is not null && sync.IsStaleAt(nowUtc) ? outOfDate : null,
        };
    }
}
