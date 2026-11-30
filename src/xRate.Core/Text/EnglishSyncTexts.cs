namespace xRate.Core.Text;

/// <summary>English texts, identical to the current SyncStatusFormatter / presenters strings.</summary>
public sealed class EnglishSyncTexts : ISyncTexts
{
    public static EnglishSyncTexts Instance { get; } = new();

    public string JustNow => "just now";

    public string MinutesAgo(int minutes) => $"{minutes} min ago";

    public string HoursAgo(int hours) => $"{hours} h ago";

    public string OnDateAt(string dateText, string timeText) => $"on {dateText} at {timeText}";

    public string RatesFrom(string dateText) => $"Rates from {dateText}";

    public string Synced(string relative, bool capitalized) => $"{(capitalized ? "Synced" : "synced")} {relative}";

    public string LastSync(string relative, bool capitalized) => $"{(capitalized ? "Last sync" : "last sync")} {relative}";

    public string LastSyncUnknown => "Last sync unknown";

    public string Syncing => "Syncing…";

    public string NoRatesOffline => "No rates available offline";

    public string Offline => "Offline";

    public string UpdateFailed => "Update failed";

    public string Separator => " · ";
}
