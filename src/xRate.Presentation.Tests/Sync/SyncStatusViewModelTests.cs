using System.Globalization;
using xRate.Core.Helpers;
using xRate.Core.Models;
using xRate.Core.Tests.TestUtilities;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Sync;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;

namespace xRate.Presentation.Tests.Sync;

public class SyncStatusViewModelTests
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

    private SyncStatusViewModel Create(IUiDispatcher? dispatcher = null, Func<CancellationToken, Task>? refresh = null) =>
        new(_rates, EnglishAppTexts.Instance, _announcer, dispatcher ?? new ImmediateDispatcher(), _clock,
            refresh ?? (_ => Task.CompletedTask));

    [Fact]
    public void Constructor_ComputesTextAndAnnouncesOnce()
    {
        using var culture = UserCulture.Override(En);
        using var vm = Create();

        Assert.Equal("Rates from 6/12 · synced 2 min ago", vm.Text);
        Assert.False(vm.HasBadge);
        Assert.False(vm.IsSyncing);
        Assert.True(vm.CanRefresh);
        Assert.Equal(["Rates from 6/12 · synced 2 min ago"], _announcer.Messages);
    }

    [Fact]
    public void Update_RelativeTimeTicks_NotAnnounced()
    {
        using var culture = UserCulture.Override(En);
        using var vm = Create();

        _clock.Advance(TimeSpan.FromMinutes(3));
        vm.Update();

        Assert.Equal("Rates from 6/12 · synced 5 min ago", vm.Text);
        Assert.Single(_announcer.Messages);
    }

    [Fact]
    public void SyncStateChanged_Offline_ShowsBadgeAndAnnounces()
    {
        using var culture = UserCulture.Override(En);
        using var vm = Create();

        _rates.LastSyncStatus = SyncStatus.Offline;
        _rates.RaiseSyncStateChanged();

        Assert.Equal(SyncBadgeKind.Offline, vm.Badge);
        Assert.Equal("Offline", vm.BadgeText);
        Assert.True(vm.HasBadge);
        Assert.Equal("Rates from 6/12 · last sync 2 min ago", vm.Text);
        Assert.Equal(2, _announcer.Messages.Count);
    }

    [Fact]
    public void SyncStateChanged_Error_ShowsUpdateFailed()
    {
        using var culture = UserCulture.Override(En);
        using var vm = Create();

        _rates.LastSyncStatus = SyncStatus.Error;
        _rates.RaiseSyncStateChanged();

        Assert.Equal(SyncBadgeKind.UpdateFailed, vm.Badge);
        Assert.Equal("Update failed", vm.BadgeText);
        Assert.Equal("Rates from 6/12", vm.Text);
    }

    [Fact]
    public void SyncStateChanged_FromBackgroundThread_IsPostedToUiThread()
    {
        using var culture = UserCulture.Override(En);
        var dispatcher = new QueuedDispatcher();
        using var vm = Create(dispatcher);

        _rates.IsSyncing = true;
        _rates.RaiseSyncStateChanged();
        Assert.False(vm.IsSyncing);
        Assert.Equal(1, dispatcher.Pending);

        dispatcher.RunAll();
        Assert.True(vm.IsSyncing);
        Assert.Equal("Syncing…", vm.Text);
    }

    [Fact]
    public async Task RefreshCommand_ShowsSyncingUntilDone()
    {
        using var culture = UserCulture.Override(En);
        var pending = new TaskCompletionSource();
        int calls = 0;
        using var vm = Create(refresh: _ => { calls++; return pending.Task; });

        var running = vm.RefreshCommand.ExecuteAsync(null);
        Assert.True(vm.IsSyncing);
        Assert.False(vm.CanRefresh);
        Assert.False(vm.RefreshCommand.CanExecute(null));
        Assert.Equal("Syncing…", vm.Text);

        pending.SetResult();
        await running;

        Assert.Equal(1, calls);
        Assert.False(vm.IsSyncing);
        Assert.True(vm.RefreshCommand.CanExecute(null));
        Assert.Equal("Rates from 6/12 · synced 2 min ago", vm.Text);
    }

    [Fact]
    public void NoRates_ShowsNoRatesText()
    {
        using var culture = UserCulture.Override(En);
        _rates.RatesDate = null;
        _rates.LastSyncUtc = null;
        using var vm = Create();

        Assert.Equal("No rates available offline", vm.Text);
        Assert.False(vm.IsVeryStale);
    }

    [Fact]
    public void Dispose_StopsFollowingSyncState()
    {
        using var culture = UserCulture.Override(En);
        var vm = Create();
        vm.Dispose();

        _rates.IsSyncing = true;
        _rates.RaiseSyncStateChanged();

        Assert.False(vm.IsSyncing);
    }
}
