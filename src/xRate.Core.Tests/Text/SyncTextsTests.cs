using System.Globalization;
using xRate.Core.Helpers;
using xRate.Core.Text;

namespace xRate.Core.Tests.Text;

public class SyncTextsTests
{
    private static readonly DateTime Now = new(2026, 11, 29, 18, 0, 0, DateTimeKind.Utc);
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    [Fact]
    public void EnglishSyncTexts_MatchCurrentStrings()
    {
        var t = EnglishSyncTexts.Instance;

        Assert.Equal("just now", t.JustNow);
        Assert.Equal("5 min ago", t.MinutesAgo(5));
        Assert.Equal("3 h ago", t.HoursAgo(3));
        Assert.Equal("on 27/11 at 14:05", t.OnDateAt("27/11", "14:05"));
        Assert.Equal("Rates from 27/11", t.RatesFrom("27/11"));
        Assert.Equal("synced 2 min ago", t.Synced("2 min ago", false));
        Assert.Equal("Synced 2 min ago", t.Synced("2 min ago", true));
        Assert.Equal("last sync 2 min ago", t.LastSync("2 min ago", false));
        Assert.Equal("Last sync 2 min ago", t.LastSync("2 min ago", true));
        Assert.Equal("Last sync unknown", t.LastSyncUnknown);
        Assert.Equal("Syncing…", t.Syncing);
        Assert.Equal("No rates available offline", t.NoRatesOffline);
        Assert.Equal("Offline", t.Offline);
        Assert.Equal("Update failed", t.UpdateFailed);
        Assert.Equal(" · ", t.Separator);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(30)]
    [InlineData(5 * 60)]
    [InlineData(3 * 3600 + 60)]
    [InlineData(2 * 86400)]
    [InlineData(-120)]
    public void FormatRelative_EnglishTexts_SameAsDefaultOverload(int secondsAgo)
    {
        var when = Now.AddSeconds(-secondsAgo);

        Assert.Equal(
            SyncStatusFormatter.FormatRelative(when, Now, French, TimeZoneInfo.Utc),
            SyncStatusFormatter.FormatRelative(when, Now, French, TimeZoneInfo.Utc, EnglishSyncTexts.Instance));
        Assert.Equal(
            SyncStatusFormatter.FormatRelative(when, Now, French),
            SyncStatusFormatter.FormatRelative(when, Now, French, EnglishSyncTexts.Instance));
    }

    [Fact]
    public void FormatRelative_LocalizedTexts_AreUsedForEveryRange()
    {
        var texts = FrenchTestSyncTexts.Instance;

        Assert.Equal("à l'instant", SyncStatusFormatter.FormatRelative(Now.AddSeconds(-10), Now, French, TimeZoneInfo.Utc, texts));
        Assert.Equal("il y a 12 min", SyncStatusFormatter.FormatRelative(Now.AddMinutes(-12), Now, French, TimeZoneInfo.Utc, texts));
        Assert.Equal("il y a 5 h", SyncStatusFormatter.FormatRelative(Now.AddHours(-5), Now, French, TimeZoneInfo.Utc, texts));
        Assert.Equal("le 27/11 à 14:05",
            SyncStatusFormatter.FormatRelative(new DateTime(2026, 11, 27, 14, 5, 0, DateTimeKind.Utc), Now, French, TimeZoneInfo.Utc, texts));
    }

    [Fact]
    public void FormatRelative_NullTexts_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => SyncStatusFormatter.FormatRelative(Now, Now, French, (ISyncTexts)null!));
    }
}
