using System.Globalization;
using xRate.Core.Helpers;
using xRate.Core.Models;
using xRate.Core.Text;

namespace xRate.Presentation.Sync;

/// <summary>
/// Texts of the "last sync" row, with localized <see cref="ISyncTexts"/>.
/// Same rules as the v1.1 SyncStatusPresenter of the app (parity covered by tests).
/// </summary>
public static class SyncStatusBuilder
{
    /// <summary>Age from which the text is highlighted as outdated.</summary>
    public static readonly TimeSpan VeryStaleAfter = TimeSpan.FromHours(24);

    /// <param name="hasRates">False when no rate is available (nothing cached).</param>
    /// <param name="isSyncing">True during a refresh (manual or automatic).</param>
    /// <param name="status">Result of the last attempt to reach the API.</param>
    /// <param name="ratesDate">Publication date of the rates; null when unknown.</param>
    /// <param name="syncedUtc">Time of the last sync (UTC); null when unknown.</param>
    /// <param name="nowUtc">Current time (UTC).</param>
    /// <param name="culture">Culture of dates and times.</param>
    /// <param name="texts">Localized texts.</param>
    public static SyncStatusView Build(
        bool hasRates,
        bool isSyncing,
        SyncStatus status,
        DateOnly? ratesDate,
        DateTime? syncedUtc,
        DateTime nowUtc,
        CultureInfo culture,
        ISyncTexts texts)
    {
        ArgumentNullException.ThrowIfNull(culture);
        ArgumentNullException.ThrowIfNull(texts);

        var badge = isSyncing ? SyncBadgeKind.None : status switch
        {
            SyncStatus.Offline => SyncBadgeKind.Offline,
            SyncStatus.Error => SyncBadgeKind.UpdateFailed,
            _ => SyncBadgeKind.None
        };
        string badgeText = badge switch
        {
            SyncBadgeKind.Offline => texts.Offline,
            SyncBadgeKind.UpdateFailed => texts.UpdateFailed,
            _ => string.Empty
        };

        if (isSyncing) return new SyncStatusView(texts.Syncing, badge, badgeText, false);
        if (!hasRates) return new SyncStatusView(texts.NoRatesOffline, badge, badgeText, false);

        string? date = ratesDate is { } d
            ? SyncStatusFormatter.FormatRatesDate(d, DateOnly.FromDateTime(nowUtc.ToLocalTime()), culture)
            : null;
        string? relative = syncedUtc is { } s
            ? SyncStatusFormatter.FormatRelative(s, nowUtc, culture, texts)
            : null;

        string text = status switch
        {
            SyncStatus.Offline => Compose(date, relative, texts, texts.LastSync),
            SyncStatus.Error => date != null ? texts.RatesFrom(date) : Compose(null, relative, texts, texts.LastSync),
            _ => Compose(date, relative, texts, texts.Synced)
        };

        bool isVeryStale = syncedUtc is not { } synced || nowUtc - synced > VeryStaleAfter;
        return new SyncStatusView(text, badge, badgeText, isVeryStale);
    }

    private static string Compose(string? date, string? relative, ISyncTexts texts, Func<string, bool, string> syncWord)
    {
        if (date != null && relative != null) return texts.RatesFrom(date) + texts.Separator + syncWord(relative, false);
        if (relative != null) return syncWord(relative, true);
        if (date != null) return texts.RatesFrom(date);
        return texts.LastSyncUnknown;
    }
}
