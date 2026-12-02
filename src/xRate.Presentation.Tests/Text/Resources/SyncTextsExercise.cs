using xRate.Core.Text;

namespace xRate.Presentation.Tests.Text.Resources;

/// <summary>Calls every member of <see cref="ISyncTexts"/> with fixed sample arguments (counts 0, 1, 2, 5).</summary>
public static class SyncTextsExercise
{
    /// <summary>(member label, value) for every member call, in a stable order.</summary>
    public static IReadOnlyList<(string Member, string Value)> CallAll(ISyncTexts s)
    {
        ArgumentNullException.ThrowIfNull(s);
        var r = new List<(string, string)>
        {
            (nameof(s.JustNow), s.JustNow),
            (nameof(s.OnDateAt), s.OnDateAt("Jan 4", "9:30 AM")),
            (nameof(s.RatesFrom), s.RatesFrom("Jan 4, 2026")),
            (nameof(s.Synced) + "(false)", s.Synced("5 min ago", false)),
            (nameof(s.Synced) + "(true)", s.Synced("5 min ago", true)),
            (nameof(s.LastSync) + "(false)", s.LastSync("5 min ago", false)),
            (nameof(s.LastSync) + "(true)", s.LastSync("5 min ago", true)),
            (nameof(s.LastSyncUnknown), s.LastSyncUnknown),
            (nameof(s.Syncing), s.Syncing),
            (nameof(s.NoRatesOffline), s.NoRatesOffline),
            (nameof(s.Offline), s.Offline),
            (nameof(s.UpdateFailed), s.UpdateFailed),
            (nameof(s.Separator), s.Separator),
        };
        foreach (int n in AppTextsExercise.Counts)
        {
            r.Add(($"{nameof(s.MinutesAgo)}({n})", s.MinutesAgo(n)));
            r.Add(($"{nameof(s.HoursAgo)}({n})", s.HoursAgo(n)));
        }
        return r;
    }
}
