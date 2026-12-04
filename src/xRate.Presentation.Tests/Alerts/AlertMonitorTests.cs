using xRate.Core.Models;
using xRate.Presentation.Alerts;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;

namespace xRate.Presentation.Tests.Alerts;

public class AlertMonitorTests
{
    private static readonly DateTime Sync1 = new(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Sync2 = Sync1.AddHours(1);

    private readonly FakeRatesService _rates = new() { LastSyncUtc = Sync1 };
    private readonly FakeAlertChecker _checker = new();
    private readonly FakeAlertNotifier _notifier = new();

    private AlertMonitor Create() => new(_rates, new AlertCheckPipeline(
        _checker, new AlertNotificationComposer(EnglishAppTexts.Instance), _notifier,
        new AlertScheduleSynchronizer(new FakeAlertStore(), new FakeBackgroundAlertTask())));

    [Fact]
    public async Task Start_ChecksCachedRatesOnce()
    {
        using var monitor = Create();

        monitor.Start();
        monitor.Start();
        await monitor.LastRun;

        Assert.Equal(1, _checker.CallCount);
    }

    [Fact]
    public void Constructed_NotStarted_NothingChecked()
    {
        using var monitor = Create();

        _rates.RaiseSyncStateChanged();

        Assert.Equal(0, _checker.CallCount);
    }

    [Fact]
    public async Task NewSuccessfulSync_ChecksOncePerLastSyncUtc()
    {
        using var monitor = Create();
        monitor.Start();
        await monitor.LastRun;

        _rates.RaiseSyncStateChanged();
        _rates.LastSyncUtc = Sync2;
        _rates.RaiseSyncStateChanged();
        await monitor.LastRun;
        _rates.RaiseSyncStateChanged();

        Assert.Equal(2, _checker.CallCount);
    }

    [Fact]
    public void SyncInProgressOrFailed_NoCheck()
    {
        _rates.LastSyncUtc = null;
        using var monitor = Create();
        monitor.Start();

        _rates.IsSyncing = true;
        _rates.LastSyncUtc = Sync2;
        _rates.RaiseSyncStateChanged();
        _rates.IsSyncing = false;
        _rates.LastSyncStatus = SyncStatus.Offline;
        _rates.RaiseSyncStateChanged();
        _rates.LastSyncStatus = SyncStatus.Error;
        _rates.RaiseSyncStateChanged();

        Assert.Equal(0, _checker.CallCount);
    }

    [Fact]
    public async Task HitAfterSync_Notified()
    {
        _checker.Hits = [TestAlerts.Hit("USD", 1.2)];
        using var monitor = Create();

        monitor.Start();
        await monitor.LastRun;

        Assert.Single(_notifier.Shown);
    }

    [Fact]
    public async Task Hit_RaisesAlertsTriggered()
    {
        _checker.Hits = [TestAlerts.Hit("USD", 1.2)];
        using var monitor = Create();
        int raised = 0;
        monitor.AlertsTriggered += (_, _) => raised++;

        monitor.Start();
        await monitor.LastRun;

        Assert.Equal(1, raised);
    }

    [Fact]
    public async Task NoHit_AlertsTriggeredNotRaised()
    {
        using var monitor = Create();
        int raised = 0;
        monitor.AlertsTriggered += (_, _) => raised++;

        monitor.Start();
        await monitor.LastRun;

        Assert.Equal(0, raised);
    }

    [Fact]
    public async Task RunsNeverOverlap()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _checker.Gate = gate.Task;
        using var monitor = Create();
        monitor.Start();
        var first = monitor.LastRun;

        _rates.LastSyncUtc = Sync2;
        _rates.RaiseSyncStateChanged();
        var second = monitor.LastRun;

        Assert.Equal(1, _checker.CallCount);
        gate.SetResult();
        await Task.WhenAll(first, second);
        Assert.Equal(2, _checker.CallCount);
    }

    [Fact]
    public async Task Disposed_StopsFollowing()
    {
        var monitor = Create();
        monitor.Start();
        await monitor.LastRun;

        monitor.Dispose();
        _rates.LastSyncUtc = Sync2;
        _rates.RaiseSyncStateChanged();

        Assert.Equal(1, _checker.CallCount);
    }
}
