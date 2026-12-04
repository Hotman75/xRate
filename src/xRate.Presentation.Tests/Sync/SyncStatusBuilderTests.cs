using System.Globalization;
using xRate.Core.Models;
using xRate.Core.Text;
using xRate.Presentation.Sync;

namespace xRate.Presentation.Tests.Sync;

/// <summary>Parité avec SyncStatusPresenter (app v1.1) : mêmes textes, badges et seuil d'obsolescence.</summary>
public class SyncStatusBuilderTests
{
    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-US");
    private static readonly DateTime Now = new(2026, 6, 15, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly RatesDate = new(2026, 6, 12);

    private static SyncStatusView Build(
        SyncStatus status,
        DateOnly? date,
        TimeSpan? age,
        bool hasRates = true,
        bool isSyncing = false,
        ISyncTexts? texts = null) =>
        SyncStatusBuilder.Build(hasRates, isSyncing, status, date, age is { } a ? Now - a : null, Now, En, texts ?? EnglishSyncTexts.Instance);

    [Theory]
    [InlineData(SyncStatus.Ok, true, 2, "Rates from 6/12 · synced 2 min ago")]
    [InlineData(SyncStatus.Ok, false, 5, "Synced 5 min ago")]
    [InlineData(SyncStatus.Ok, true, null, "Rates from 6/12")]
    [InlineData(SyncStatus.Ok, false, null, "Last sync unknown")]
    [InlineData(SyncStatus.Offline, true, 180, "Rates from 6/12 · last sync 3 h ago")]
    [InlineData(SyncStatus.Offline, false, 180, "Last sync 3 h ago")]
    [InlineData(SyncStatus.Offline, true, null, "Rates from 6/12")]
    [InlineData(SyncStatus.Offline, false, null, "Last sync unknown")]
    [InlineData(SyncStatus.Error, true, 30, "Rates from 6/12")]
    [InlineData(SyncStatus.Error, false, 0, "Last sync just now")]
    [InlineData(SyncStatus.Error, false, null, "Last sync unknown")]
    public void Build_Text_MatchesPresenter(SyncStatus status, bool hasDate, int? ageMinutes, string expected)
    {
        var view = Build(status, hasDate ? RatesDate : null, ageMinutes is { } m ? TimeSpan.FromMinutes(m) : null);
        Assert.Equal(expected, view.Text);
    }

    [Theory]
    [InlineData(SyncStatus.Ok, SyncBadgeKind.None, "")]
    [InlineData(SyncStatus.Offline, SyncBadgeKind.Offline, "Offline")]
    [InlineData(SyncStatus.Error, SyncBadgeKind.UpdateFailed, "Update failed")]
    public void Build_Badge_FollowsStatus(SyncStatus status, SyncBadgeKind badge, string badgeText)
    {
        var view = Build(status, RatesDate, TimeSpan.FromMinutes(1));
        Assert.Equal(badge, view.Badge);
        Assert.Equal(badgeText, view.BadgeText);
    }

    [Fact]
    public void Build_Syncing_NoBadge_NotStale()
    {
        var view = Build(SyncStatus.Offline, null, null, isSyncing: true);
        Assert.Equal(new SyncStatusView("Syncing…", SyncBadgeKind.None, "", false), view);
    }

    [Fact]
    public void Build_NoRates_KeepsBadge_NotStale()
    {
        var view = Build(SyncStatus.Offline, RatesDate, TimeSpan.FromDays(3), hasRates: false);
        Assert.Equal(new SyncStatusView("No rates available offline", SyncBadgeKind.Offline, "Offline", false), view);
    }

    [Theory]
    [InlineData(23 * 60, false)]
    [InlineData(24 * 60, false)]
    [InlineData(24 * 60 + 1, true)]
    [InlineData(null, true)]
    public void Build_VeryStale_After24Hours(int? ageMinutes, bool expected)
    {
        var view = Build(SyncStatus.Ok, RatesDate, ageMinutes is { } m ? TimeSpan.FromMinutes(m) : null);
        Assert.Equal(expected, view.IsVeryStale);
    }

    [Fact]
    public void Build_OtherYear_ShowsYear()
    {
        var view = Build(SyncStatus.Ok, new DateOnly(2025, 12, 31), null);
        Assert.Equal("Rates from 12/31/2025", view.Text);
    }

    [Fact]
    public void Build_LocalizedTexts_AreUsed()
    {
        var view = Build(SyncStatus.Offline, RatesDate, TimeSpan.FromMinutes(2), texts: new TestTexts());
        Assert.Equal("Taux du 6/12 | dernière synchro il y a 2 min", view.Text);
        Assert.Equal("Hors ligne", view.BadgeText);
    }

    private sealed class TestTexts : ISyncTexts
    {
        public string JustNow => "à l'instant";
        public string MinutesAgo(int minutes) => $"il y a {minutes} min";
        public string HoursAgo(int hours) => $"il y a {hours} h";
        public string OnDateAt(string dateText, string timeText) => $"le {dateText} à {timeText}";
        public string RatesFrom(string dateText) => $"Taux du {dateText}";
        public string Synced(string relative, bool capitalized) => $"{(capitalized ? "Synchro" : "synchro")} {relative}";
        public string LastSync(string relative, bool capitalized) => $"{(capitalized ? "Dernière synchro" : "dernière synchro")} {relative}";
        public string LastSyncUnknown => "Synchro inconnue";
        public string Syncing => "Synchronisation…";
        public string NoRatesOffline => "Aucun taux hors ligne";
        public string Offline => "Hors ligne";
        public string UpdateFailed => "Échec de la mise à jour";
        public string Separator => " | ";
    }
}
