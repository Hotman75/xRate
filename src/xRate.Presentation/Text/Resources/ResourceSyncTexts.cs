using System.Globalization;
using xRate.Core.Helpers;
using xRate.Core.Text;

namespace xRate.Presentation.Text.Resources;

/// <summary>
/// Sync row texts read from the resw (keys <c>Sync*</c>, same names as the extension), falling back to
/// <paramref name="fallback"/> (<see cref="EnglishSyncTexts"/> by default) per missing key.
/// </summary>
/// <param name="source">Localized strings.</param>
/// <param name="fallback">Texts used for a missing key; English by default.</param>
/// <param name="culture">Culture of the minutes and hours; <see cref="UserCulture.Current"/> by default.</param>
public sealed class ResourceSyncTexts(IStringSource source, ISyncTexts? fallback = null, Func<CultureInfo>? culture = null)
    : ISyncTexts
{
    private readonly ResourceTextFormatter _text = new(source, culture ?? (static () => UserCulture.Current));
    private readonly ISyncTexts _english = fallback ?? EnglishSyncTexts.Instance;

    public string JustNow => _text.Get("SyncJustNow", _english.JustNow);

    public string MinutesAgo(int minutes) =>
        _text.Format("SyncMinutesAgo", () => _english.MinutesAgo(minutes), _text.Count(minutes));

    public string HoursAgo(int hours) =>
        _text.Format("SyncHoursAgo", () => _english.HoursAgo(hours), _text.Count(hours));

    public string OnDateAt(string dateText, string timeText) =>
        _text.Format("SyncOnDateAt", () => _english.OnDateAt(dateText, timeText), dateText, timeText);

    public string RatesFrom(string dateText) =>
        _text.Format("SyncRatesFrom", () => _english.RatesFrom(dateText), dateText);

    public string Synced(string relative, bool capitalized) =>
        _text.Format(capitalized ? "SyncSyncedCapitalized" : "SyncSynced", () => _english.Synced(relative, capitalized), relative);

    public string LastSync(string relative, bool capitalized) =>
        _text.Format(capitalized ? "SyncLastSyncCapitalized" : "SyncLastSync", () => _english.LastSync(relative, capitalized), relative);

    public string LastSyncUnknown => _text.Get("SyncLastSyncUnknown", _english.LastSyncUnknown);

    public string Syncing => _text.Get("SyncSyncing", _english.Syncing);

    public string NoRatesOffline => _text.Get("SyncNoRatesOffline", _english.NoRatesOffline);

    public string Offline => _text.Get("SyncOffline", _english.Offline);

    public string UpdateFailed => _text.Get("SyncUpdateFailed", _english.UpdateFailed);

    public string Separator => _text.Get("SyncSeparator", _english.Separator);
}
