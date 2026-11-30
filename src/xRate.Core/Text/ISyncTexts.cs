namespace xRate.Core.Text;

/// <summary>
/// Texts of the "last sync" row and badges (SyncStatusFormatter, App SyncStatusPresenter,
/// extension SyncInfoPresenter), so they can be localized.
/// </summary>
public interface ISyncTexts
{
    /// <summary>"just now"</summary>
    string JustNow { get; }

    /// <summary>"{minutes} min ago"</summary>
    string MinutesAgo(int minutes);

    /// <summary>"{hours} h ago"</summary>
    string HoursAgo(int hours);

    /// <summary>"on {dateText} at {timeText}"</summary>
    string OnDateAt(string dateText, string timeText);

    /// <summary>"Rates from {dateText}"</summary>
    string RatesFrom(string dateText);

    /// <summary>"synced {relative}" / "Synced {relative}" at the start of the text.</summary>
    string Synced(string relative, bool capitalized);

    /// <summary>"last sync {relative}" / "Last sync {relative}" at the start of the text.</summary>
    string LastSync(string relative, bool capitalized);

    /// <summary>"Last sync unknown"</summary>
    string LastSyncUnknown { get; }

    /// <summary>"Syncing…"</summary>
    string Syncing { get; }

    /// <summary>"No rates available offline"</summary>
    string NoRatesOffline { get; }

    /// <summary>"Offline" (badge / tag)</summary>
    string Offline { get; }

    /// <summary>"Update failed" (badge / tag)</summary>
    string UpdateFailed { get; }

    /// <summary>" · " between the parts of the row.</summary>
    string Separator { get; }
}
