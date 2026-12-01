using System.Globalization;
using xRate.Core.Helpers;
using xRate.Core.Tests.TestUtilities;
using xRate.Presentation.Sync;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;

namespace xRate.Presentation.Tests.Sync;

/// <summary>Footer text with the rates provider: "Frankfurter · Rates from 6/12 · synced 2 min ago".</summary>
public class SyncStatusSourceNameTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);
    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-US");

    private readonly FakeRatesService _rates = new()
    {
        RatesDate = new DateOnly(2026, 6, 12),
        LastSyncUtc = Now.UtcDateTime.AddMinutes(-2),
    };
    private readonly FakeAnnouncer _announcer = new();
    private readonly ManualTimeProvider _clock = new(Now);

    private SyncStatusViewModel Create() =>
        new(_rates, EnglishAppTexts.Instance, _announcer, new ImmediateDispatcher(), _clock, _ => Task.CompletedTask);

    [Fact]
    public void DisplayText_PrefixesSourceName_TextAndAnnouncementUnchanged()
    {
        using var culture = UserCulture.Override(En);
        using var vm = Create();

        Assert.Equal("Frankfurter", vm.SourceName);
        Assert.Equal("Frankfurter · Rates from 6/12 · synced 2 min ago", vm.DisplayText);
        Assert.Equal("Rates from 6/12 · synced 2 min ago", vm.Text);
        Assert.Equal(["Rates from 6/12 · synced 2 min ago"], _announcer.Messages);
    }

    [Fact]
    public void SourceChange_AfterFallback_FollowsProvider()
    {
        using var culture = UserCulture.Override(En);
        using var vm = Create();

        _rates.RatesSource = "fawazahmed0";
        _rates.RaiseSyncStateChanged();

        Assert.Equal("fawazahmed0", vm.SourceName);
        Assert.Equal("fawazahmed0 · Rates from 6/12 · synced 2 min ago", vm.DisplayText);
    }

    [Fact]
    public void Syncing_DisplayTextWithoutSource()
    {
        using var culture = UserCulture.Override(En);
        using var vm = Create();

        _rates.IsSyncing = true;
        _rates.RaiseSyncStateChanged();

        Assert.Equal("Syncing…", vm.DisplayText);
    }

    [Fact]
    public void NoRates_DisplayTextWithoutSource()
    {
        using var culture = UserCulture.Override(En);
        _rates.RatesDate = null;
        _rates.LastSyncUtc = null;
        using var vm = Create();

        Assert.Equal("No rates available offline", vm.DisplayText);
    }
}
