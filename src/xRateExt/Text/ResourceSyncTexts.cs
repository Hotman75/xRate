using System;
using System.Globalization;
using xRate.Core.Text;
using xRateExt.Helpers;

namespace xRateExt.Text;

/// <summary>
/// Sync texts read from the extension resources (keys <c>Sync*</c>), falling back to
/// <see cref="EnglishSyncTexts"/> when a key is missing.
/// </summary>
internal sealed class ResourceSyncTexts : ISyncTexts
{
    public static ResourceSyncTexts Instance { get; } = new();

    private static EnglishSyncTexts English => EnglishSyncTexts.Instance;

    public string JustNow => Loc.Get("SyncJustNow", English.JustNow);

    public string MinutesAgo(int minutes) =>
        ResourceFormat.Get("SyncMinutesAgo", () => English.MinutesAgo(minutes), minutes.ToString(CultureInfo.CurrentCulture));

    public string HoursAgo(int hours) =>
        ResourceFormat.Get("SyncHoursAgo", () => English.HoursAgo(hours), hours.ToString(CultureInfo.CurrentCulture));

    public string OnDateAt(string dateText, string timeText) =>
        ResourceFormat.Get("SyncOnDateAt", () => English.OnDateAt(dateText, timeText), dateText, timeText);

    public string RatesFrom(string dateText) =>
        ResourceFormat.Get("SyncRatesFrom", () => English.RatesFrom(dateText), dateText);

    public string Synced(string relative, bool capitalized) =>
        ResourceFormat.Get(capitalized ? "SyncSyncedCapitalized" : "SyncSynced", () => English.Synced(relative, capitalized), relative);

    public string LastSync(string relative, bool capitalized) =>
        ResourceFormat.Get(capitalized ? "SyncLastSyncCapitalized" : "SyncLastSync", () => English.LastSync(relative, capitalized), relative);

    public string LastSyncUnknown => Loc.Get("SyncLastSyncUnknown", English.LastSyncUnknown);

    public string Syncing => Loc.Get("SyncSyncing", English.Syncing);

    public string NoRatesOffline => Loc.Get("SyncNoRatesOffline", English.NoRatesOffline);

    public string Offline => Loc.Get("SyncOffline", English.Offline);

    public string UpdateFailed => Loc.Get("SyncUpdateFailed", English.UpdateFailed);

    public string Separator => Loc.Get("SyncSeparator", English.Separator);
}
