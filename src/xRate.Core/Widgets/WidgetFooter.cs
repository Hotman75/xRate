using System.Globalization;
using xRate.Core.Helpers;
using xRate.Core.Text;

namespace xRate.Core.Widgets;

/// <summary>Footer texts of the widget cards ("Frankfurter · Rates from 29/11 · synced 2 min ago").</summary>
internal static class WidgetFooter
{
    /// <summary>Source, rates date and sync age, joined by the separator; parts that are unknown are skipped.</summary>
    public static string Full(WidgetCardInput input, CultureInfo culture, ISyncTexts texts, TimeZoneInfo zone)
    {
        var parts = new List<string>(3);
        if (!string.IsNullOrWhiteSpace(input.SourceName)) parts.Add(input.SourceName.Trim());
        if (input.RatesDate is { } date) parts.Add(texts.RatesFrom(RatesDate(date, input.NowUtc, culture, zone)));
        if (input.FetchedAtUtc is { } fetched) parts.Add(texts.Synced(Relative(fetched, input.NowUtc, culture, zone, texts), parts.Count == 0));

        if (input.RatesDate is null && input.FetchedAtUtc is null) parts.Add(texts.LastSyncUnknown);
        return string.Join(texts.Separator, parts);
    }

    /// <summary>"Synced 2 min ago", otherwise "Rates from 29/11", otherwise "Last sync unknown".</summary>
    public static string Short(WidgetCardInput input, CultureInfo culture, ISyncTexts texts, TimeZoneInfo zone)
    {
        if (input.FetchedAtUtc is { } fetched) return texts.Synced(Relative(fetched, input.NowUtc, culture, zone, texts), true);
        if (input.RatesDate is { } date) return texts.RatesFrom(RatesDate(date, input.NowUtc, culture, zone));
        return texts.LastSyncUnknown;
    }

    private static string RatesDate(DateOnly date, DateTime nowUtc, CultureInfo culture, TimeZoneInfo zone)
    {
        var utc = nowUtc.Kind == DateTimeKind.Local ? nowUtc.ToUniversalTime() : DateTime.SpecifyKind(nowUtc, DateTimeKind.Utc);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utc, zone));
        return SyncStatusFormatter.FormatRatesDate(date, today, culture);
    }

    private static string Relative(DateTime fetchedUtc, DateTime nowUtc, CultureInfo culture, TimeZoneInfo zone, ISyncTexts texts) =>
        SyncStatusFormatter.FormatRelative(fetchedUtc, nowUtc, culture, zone, texts);
}
