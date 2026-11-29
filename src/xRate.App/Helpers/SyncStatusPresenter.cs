using System;
using System.Globalization;
using xRate.Core.Helpers;
using xRate.Core.Models;

namespace xRate.App.Helpers;

/// <summary>Badge shown before the "last sync" text.</summary>
public enum SyncBadgeKind
{
    None,
    Offline,
    UpdateFailed
}

/// <summary>What the "last sync" row should display.</summary>
public readonly record struct SyncStatusView(string Text, SyncBadgeKind Badge, bool IsVeryStale);

/// <summary>Builds the English texts of the "last sync" row (no UI dependency).</summary>
public static class SyncStatusPresenter
{
    /// <summary>Age from which the text is highlighted as outdated.</summary>
    public static readonly TimeSpan VeryStaleAfter = TimeSpan.FromHours(24);

    public static SyncStatusView Build(
        bool hasRates,
        bool isSyncing,
        SyncStatus status,
        DateOnly? ratesDate,
        DateTime? syncedUtc,
        DateTime nowUtc,
        CultureInfo culture)
    {
        var badge = isSyncing ? SyncBadgeKind.None : status switch
        {
            SyncStatus.Offline => SyncBadgeKind.Offline,
            SyncStatus.Error => SyncBadgeKind.UpdateFailed,
            _ => SyncBadgeKind.None
        };

        if (isSyncing) return new SyncStatusView("Syncing…", badge, false);
        if (!hasRates) return new SyncStatusView("No rates available offline", badge, false);

        string? date = ratesDate is { } d
            ? SyncStatusFormatter.FormatRatesDate(d, DateOnly.FromDateTime(nowUtc.ToLocalTime()), culture)
            : null;
        string? relative = syncedUtc is { } s
            ? SyncStatusFormatter.FormatRelative(s, nowUtc, culture)
            : null;

        string text = status switch
        {
            SyncStatus.Offline => Compose(date, relative, "last sync", "Last sync"),
            SyncStatus.Error => date != null ? $"Rates from {date}" : Compose(null, relative, "last sync", "Last sync"),
            _ => Compose(date, relative, "synced", "Synced")
        };

        bool isVeryStale = syncedUtc is not { } synced || nowUtc - synced > VeryStaleAfter;
        return new SyncStatusView(text, badge, isVeryStale);
    }

    private static string Compose(string? date, string? relative, string syncWord, string syncWordCapitalized)
    {
        if (date != null && relative != null) return $"Rates from {date} · {syncWord} {relative}";
        if (relative != null) return $"{syncWordCapitalized} {relative}";
        if (date != null) return $"Rates from {date}";
        return "Last sync unknown";
    }
}
