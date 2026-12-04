using xRate.Presentation.Abstractions;
using xRate.Presentation.Alerts;
using xRate.Presentation.Tests.Fakes;

namespace xRate.Presentation.Tests.Alerts;

public class AlertScheduleSynchronizerTests
{
    private readonly FakeAlertStore _store = new();
    private readonly FakeBackgroundAlertTask _task = new();

    private AlertScheduleSynchronizer Create() => new(_store, _task);

    [Fact]
    public async Task ActiveAlert_Registers()
    {
        _store.Alerts.Add(TestAlerts.Create(enabled: false));
        _store.Alerts.Add(TestAlerts.Create(enabled: true));
        var sync = Create();

        var access = await sync.SyncAsync(TestContext.Current.CancellationToken);

        Assert.Equal(BackgroundAccess.Granted, access);
        Assert.Equal(1, _task.RegisterCount);
        Assert.Equal(0, _task.UnregisterCount);
        Assert.Equal(BackgroundAccess.Granted, sync.LastAccess);
    }

    [Fact]
    public async Task NoActiveAlert_Unregisters()
    {
        _store.Alerts.Add(TestAlerts.Create(enabled: false));
        var sync = Create();

        var access = await sync.SyncAsync(TestContext.Current.CancellationToken);

        Assert.Null(access);
        Assert.Equal(0, _task.RegisterCount);
        Assert.Equal(1, _task.UnregisterCount);
    }

    [Fact]
    public async Task NoAlert_Unregisters()
    {
        Assert.Null(await Create().SyncAsync(TestContext.Current.CancellationToken));
        Assert.Equal(1, _task.UnregisterCount);
    }

    [Fact]
    public async Task Denied_ReturnedAndAccessChangedRaised()
    {
        _store.Alerts.Add(TestAlerts.Create());
        _task.Access = BackgroundAccess.Denied;
        var sync = Create();
        int changed = 0;
        sync.AccessChanged += (_, _) => changed++;

        Assert.Equal(BackgroundAccess.Denied, await sync.SyncAsync(TestContext.Current.CancellationToken));
        Assert.Equal(BackgroundAccess.Denied, await sync.SyncAsync(TestContext.Current.CancellationToken));

        Assert.Equal(1, changed);
        Assert.Equal(BackgroundAccess.Denied, sync.LastAccess);
    }

    [Fact]
    public async Task UnreadableStore_TaskUntouched()
    {
        _store.LoadFailure = new IOException("locked");

        Assert.Null(await Create().SyncAsync(TestContext.Current.CancellationToken));
        Assert.Equal(0, _task.RegisterCount);
        Assert.Equal(0, _task.UnregisterCount);
    }
}
