using xRate.Core.Alerts;
using xRate.Core.Tests.TestUtilities;
using static xRate.Core.Tests.Alerts.AlertTestData;

namespace xRate.Core.Tests.Alerts;

public class AlertManagerTests
{
    private static readonly AlertDraft EurUsdAbove = new("EUR", "USD", AlertDirection.Above, 1.10, Rearm: false);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static (AlertManager Manager, FakeAlertStore Store, List<int> Changes) Create(params RateAlert[] alerts)
    {
        var store = new FakeAlertStore(alerts);
        var manager = new AlertManager(store);
        var changes = new List<int>();
        manager.Changed += (_, _) => changes.Add(1);
        return (manager, store, changes);
    }

    [Fact]
    public async Task Add_SavesEnabledAlert_LastSideFromCurrentRate_RaisesChanged()
    {
        var (manager, store, changes) = Create();

        var result = await manager.AddAsync(EurUsdAbove, currentRate: 1.05, Ct);

        Assert.Equal(AlertValidationError.None, result.Error);
        var saved = Assert.Single(store.Alerts);
        Assert.Equal(result.Alert, saved);
        Assert.NotEqual(Guid.Empty, saved.Id);
        Assert.True(saved.IsEnabled);
        Assert.False(saved.Rearm);
        Assert.Null(saved.LastTriggeredUtc);
        Assert.Equal(AlertDirection.Below, saved.LastSide);
        Assert.Single(changes);
    }

    [Fact]
    public async Task Add_ThresholdAlreadyCrossed_LastSideIsTargetSide()
    {
        var (manager, store, _) = Create();

        await manager.AddAsync(EurUsdAbove, currentRate: 1.20, Ct);

        Assert.Equal(AlertDirection.Above, store.Alerts[0].LastSide);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0.0)]
    [InlineData(double.NaN)]
    public async Task Add_RateUnknownOrInvalid_LastSideNull(double? rate)
    {
        var (manager, store, _) = Create();

        await manager.AddAsync(EurUsdAbove, rate, Ct);

        Assert.Null(store.Alerts[0].LastSide);
    }

    [Fact]
    public async Task Add_NormalizesCodes()
    {
        var (manager, store, _) = Create();

        await manager.AddAsync(new AlertDraft(" eur ", "usd", AlertDirection.Below, 1.0, true), null, Ct);

        Assert.Equal("EUR", store.Alerts[0].Base);
        Assert.Equal("USD", store.Alerts[0].Quote);
    }

    [Fact]
    public async Task Add_51st_RefusedTooMany_NothingWritten()
    {
        var full = Enumerable.Range(0, AlertValidator.MaxAlerts).Select(_ => Alert()).ToArray();
        var (manager, store, changes) = Create(full);

        var result = await manager.AddAsync(EurUsdAbove, 1.0, Ct);

        Assert.Equal(AlertValidationError.TooManyAlerts, result.Error);
        Assert.Null(result.Alert);
        Assert.Equal(0, store.SaveCount);
        Assert.Empty(changes);
    }

    [Fact]
    public async Task Add_50th_Accepted()
    {
        var almost = Enumerable.Range(0, AlertValidator.MaxAlerts - 1).Select(_ => Alert()).ToArray();
        var (manager, store, _) = Create(almost);

        var result = await manager.AddAsync(EurUsdAbove, 1.0, Ct);

        Assert.Equal(AlertValidationError.None, result.Error);
        Assert.Equal(AlertValidator.MaxAlerts, store.Alerts.Count);
    }

    [Theory]
    [InlineData("EUR", "EUR", 1.1, AlertValidationError.SameCurrency)]
    [InlineData("EUR", "USD", 0.0, AlertValidationError.InvalidThreshold)]
    [InlineData("EUR", "USD", double.PositiveInfinity, AlertValidationError.InvalidThreshold)]
    [InlineData("", "USD", 1.1, AlertValidationError.InvalidBase)]
    [InlineData("EUR", "1", 1.1, AlertValidationError.InvalidQuote)]
    public async Task Add_InvalidDraft_Refused(string @base, string quote, double threshold, AlertValidationError expected)
    {
        var (manager, store, changes) = Create();

        var result = await manager.AddAsync(new AlertDraft(@base, quote, AlertDirection.Above, threshold, false), 1.0, Ct);

        Assert.Equal(expected, result.Error);
        Assert.Equal(0, store.SaveCount);
        Assert.Empty(changes);
    }

    [Fact]
    public async Task Update_ReplacesAlert_ResetsState()
    {
        var other = Alert(quote: "GBP");
        var old = Alert(threshold: 1.0, isEnabled: false, rearm: false, lastTriggeredUtc: Now, lastSide: AlertDirection.Above);
        var (manager, store, changes) = Create(other, old);

        var result = await manager.UpdateAsync(old.Id,
            new AlertDraft("EUR", "JPY", AlertDirection.Below, 160, Rearm: true), currentRate: 165, Ct);

        Assert.Equal(AlertValidationError.None, result.Error);
        Assert.Equal(2, store.Alerts.Count);
        Assert.Equal(other, store.Alerts[0]);
        var updated = store.Alerts[1];
        Assert.Equal(result.Alert, updated);
        Assert.Equal(old.Id, updated.Id);
        Assert.Equal("JPY", updated.Quote);
        Assert.Equal(AlertDirection.Below, updated.Direction);
        Assert.Equal(160, updated.Threshold);
        Assert.True(updated.IsEnabled);
        Assert.True(updated.Rearm);
        Assert.Null(updated.LastTriggeredUtc);
        Assert.Equal(AlertDirection.Above, updated.LastSide);
        Assert.Single(changes);
    }

    [Fact]
    public async Task Update_Missing_NotFound()
    {
        var (manager, store, changes) = Create(Alert());

        var result = await manager.UpdateAsync(Guid.NewGuid(), EurUsdAbove, 1.0, Ct);

        Assert.Equal(AlertValidationError.NotFound, result.Error);
        Assert.Equal(0, store.SaveCount);
        Assert.Empty(changes);
    }

    [Fact]
    public async Task Update_InvalidDraft_Refused()
    {
        var alert = Alert();
        var (manager, store, _) = Create(alert);

        var result = await manager.UpdateAsync(alert.Id, EurUsdAbove with { Threshold = -1 }, 1.0, Ct);

        Assert.Equal(AlertValidationError.InvalidThreshold, result.Error);
        Assert.Equal(0, store.SaveCount);
    }

    [Fact]
    public async Task SetEnabled_Disable_KeepsLastSide()
    {
        var alert = Alert(lastSide: AlertDirection.Above);
        var (manager, store, changes) = Create(alert);

        Assert.True(await manager.SetEnabledAsync(alert.Id, false, 0.5, Ct));

        Assert.False(store.Alerts[0].IsEnabled);
        Assert.Equal(AlertDirection.Above, store.Alerts[0].LastSide);
        Assert.Single(changes);
    }

    [Fact]
    public async Task SetEnabled_Reactivation_RecomputesLastSide()
    {
        var alert = Alert(threshold: 1.10, isEnabled: false, rearm: false, lastTriggeredUtc: Now, lastSide: AlertDirection.Above);
        var (manager, store, changes) = Create(alert);

        Assert.True(await manager.SetEnabledAsync(alert.Id, true, currentRate: 1.05, Ct));

        Assert.True(store.Alerts[0].IsEnabled);
        Assert.Equal(AlertDirection.Below, store.Alerts[0].LastSide);
        Assert.Single(changes);
    }

    [Fact]
    public async Task SetEnabled_SameState_TrueWithoutWrite()
    {
        var alert = Alert();
        var (manager, store, changes) = Create(alert);

        Assert.True(await manager.SetEnabledAsync(alert.Id, true, 1.0, Ct));

        Assert.Equal(0, store.SaveCount);
        Assert.Empty(changes);
    }

    [Fact]
    public async Task SetEnabled_Missing_False()
    {
        var (manager, _, changes) = Create(Alert());

        Assert.False(await manager.SetEnabledAsync(Guid.NewGuid(), true, 1.0, Ct));
        Assert.Empty(changes);
    }

    [Fact]
    public async Task Delete_RemovesAlert_RaisesChanged()
    {
        var keep = Alert(quote: "GBP");
        var remove = Alert();
        var (manager, store, changes) = Create(keep, remove);

        Assert.True(await manager.DeleteAsync(remove.Id, Ct));

        Assert.Equal(keep, Assert.Single(store.Alerts));
        Assert.Single(changes);
    }

    [Fact]
    public async Task Delete_Missing_False()
    {
        var (manager, store, changes) = Create(Alert());

        Assert.False(await manager.DeleteAsync(Guid.NewGuid(), Ct));
        Assert.Equal(0, store.SaveCount);
        Assert.Empty(changes);
    }

    [Fact]
    public async Task Mutation_ReloadsUnderLock_KeepsEditOfOtherProcess()
    {
        var (manager, store, _) = Create();
        var addedByTask = Alert(quote: "CHF");
        store.OnLockAcquired = () => store.Alerts = [addedByTask];

        await manager.AddAsync(EurUsdAbove, 1.0, Ct);

        Assert.Equal(2, store.Alerts.Count);
        Assert.Equal(addedByTask, store.Alerts[0]);
    }

    [Fact]
    public async Task LockTimeout_SaveFailed_NoChanged()
    {
        using var temp = new TempDirectory();
        string lockName = UniqueLockName();
        var store = new AlertStore(temp.File("alerts.json"), lockName, TimeSpan.FromMilliseconds(200));
        var holder = new AlertStore(temp.File("alerts.json"), lockName);
        var manager = new AlertManager(store);
        int changes = 0;
        manager.Changed += (_, _) => changes++;

        var acquired = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var held = holder.WithLockAsync(async _ =>
        {
            acquired.SetResult();
            await release.Task;
            return 0;
        }, Ct);
        await acquired.Task;

        try
        {
            var result = await manager.AddAsync(EurUsdAbove, 1.0, Ct);
            bool deleted = await manager.DeleteAsync(Guid.NewGuid(), Ct);
            bool toggled = await manager.SetEnabledAsync(Guid.NewGuid(), true, 1.0, Ct);

            Assert.Equal(AlertValidationError.SaveFailed, result.Error);
            Assert.Null(result.Alert);
            Assert.False(deleted);
            Assert.False(toggled);
            Assert.Equal(0, changes);
        }
        finally
        {
            release.SetResult();
            await held;
        }
        Assert.Empty(await store.LoadAsync(Ct));
    }

    [Fact]
    public async Task SaveError_SaveFailed()
    {
        var (manager, store, changes) = Create();
        store.SaveError = new IOException("disk full");

        var result = await manager.AddAsync(EurUsdAbove, 1.0, Ct);

        Assert.Equal(AlertValidationError.SaveFailed, result.Error);
        Assert.Empty(changes);
    }

    [Fact]
    public async Task List_LoadError_Empty()
    {
        var (manager, store, _) = Create(Alert());
        store.LoadError = new IOException("locked");

        Assert.Empty(await manager.ListAsync(Ct));
    }

    [Fact]
    public async Task Cancellation_Propagates()
    {
        var (manager, store, _) = Create();
        store.LockError = new OperationCanceledException();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => manager.AddAsync(EurUsdAbove, 1.0, Ct));
    }

    [Fact]
    public async Task RealStore_AddThenList_RoundTrips()
    {
        using var temp = new TempDirectory();
        var manager = new AlertManager(new AlertStore(temp.File("alerts.json"), UniqueLockName()));

        var added = await manager.AddAsync(EurUsdAbove, 1.05, Ct);
        var listed = await manager.ListAsync(Ct);

        Assert.Equal(added.Alert, Assert.Single(listed));
    }
}
