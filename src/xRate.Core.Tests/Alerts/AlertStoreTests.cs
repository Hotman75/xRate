using xRate.Core.Alerts;
using xRate.Core.Tests.TestUtilities;
using static xRate.Core.Tests.Alerts.AlertTestData;

namespace xRate.Core.Tests.Alerts;

public class AlertStoreTests
{
    private static AlertStore CreateStore(TempDirectory temp, TimeSpan? lockTimeout = null) =>
        new(temp.File("alerts.json"), UniqueLockName(), lockTimeout);

    [Fact]
    public async Task MissingFile_LoadsEmptyList()
    {
        using var temp = new TempDirectory();

        var alerts = await CreateStore(temp).LoadAsync(TestContext.Current.CancellationToken);

        Assert.Empty(alerts);
    }

    [Fact]
    public async Task SaveThenLoad_RoundTripsEveryField()
    {
        using var temp = new TempDirectory();
        var store = CreateStore(temp);
        var ct = TestContext.Current.CancellationToken;
        var alert = Alert(@base: "XAU", quote: "USDT", direction: AlertDirection.Below, threshold: 2345.678,
            rearm: false, lastTriggeredUtc: Now, lastSide: AlertDirection.Above);

        await store.SaveAsync([alert, Alert()], ct);
        var loaded = await store.LoadAsync(ct);

        Assert.Equal(2, loaded.Count);
        Assert.Equal(alert, loaded[0]);
        Assert.Equal(DateTimeKind.Utc, loaded[0].LastTriggeredUtc!.Value.Kind);
    }

    [Fact]
    public async Task Save_WritesReadableJsonWithEnumNames()
    {
        using var temp = new TempDirectory();
        var store = CreateStore(temp);

        await store.SaveAsync([Alert(direction: AlertDirection.Below)], TestContext.Current.CancellationToken);
        string json = await File.ReadAllTextAsync(temp.File("alerts.json"), TestContext.Current.CancellationToken);

        Assert.Contains("\"version\": 1", json);
        Assert.Contains("\"direction\": \"Below\"", json);
    }

    [Fact]
    public async Task Save_NormalizesCodes()
    {
        using var temp = new TempDirectory();
        var store = CreateStore(temp);
        var ct = TestContext.Current.CancellationToken;

        await store.SaveAsync([Alert(@base: "eur", quote: " usd")], ct);
        var loaded = await store.LoadAsync(ct);

        Assert.Equal("EUR", loaded[0].Base);
        Assert.Equal("USD", loaded[0].Quote);
    }

    [Fact]
    public async Task Save_InvalidList_ThrowsAndKeepsFile()
    {
        using var temp = new TempDirectory();
        var store = CreateStore(temp);
        var ct = TestContext.Current.CancellationToken;
        await store.SaveAsync([Alert()], ct);

        var tooMany = Enumerable.Range(0, AlertValidator.MaxAlerts + 1).Select(_ => Alert()).ToList();
        await Assert.ThrowsAsync<ArgumentException>(() => store.SaveAsync(tooMany, ct));
        await Assert.ThrowsAsync<ArgumentException>(() => store.SaveAsync([Alert(threshold: 0)], ct));

        Assert.Single(await store.LoadAsync(ct));
    }

    [Fact]
    public async Task Save_CreatesMissingDirectory()
    {
        using var temp = new TempDirectory();
        var store = new AlertStore(Path.Combine(temp.Path, "sub", "alerts.json"), UniqueLockName());
        var ct = TestContext.Current.CancellationToken;

        await store.SaveAsync([Alert()], ct);

        Assert.Single(await store.LoadAsync(ct));
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("""{ "version": 1, "alerts": [ { "id": "6f1c0b8e-0000-0000-0000-000000000001", "direction": "Sideways" } ] }""")]
    public async Task CorruptedFile_LoadsEmptyAndMovesFileToBak(string content)
    {
        using var temp = new TempDirectory();
        var store = CreateStore(temp);
        string path = temp.File("alerts.json");
        await File.WriteAllTextAsync(path, content, TestContext.Current.CancellationToken);

        var alerts = await store.LoadAsync(TestContext.Current.CancellationToken);

        Assert.Empty(alerts);
        Assert.False(File.Exists(path));
        Assert.Equal(content, await File.ReadAllTextAsync(store.BackupPath, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task CorruptedFile_ExistingBak_IsReplaced()
    {
        using var temp = new TempDirectory();
        var store = CreateStore(temp);
        await File.WriteAllTextAsync(store.BackupPath, "old", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(temp.File("alerts.json"), "garbage", TestContext.Current.CancellationToken);

        await store.LoadAsync(TestContext.Current.CancellationToken);

        Assert.Equal("garbage", await File.ReadAllTextAsync(store.BackupPath, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task InvalidAndDuplicateEntries_AreSkipped()
    {
        using var temp = new TempDirectory();
        var store = CreateStore(temp);
        const string json = """
            {
              "version": 1,
              "alerts": [
                { "id": "00000000-0000-0000-0000-00000000000a", "base": "eur", "quote": "usd", "direction": "Above", "threshold": 1.1, "isEnabled": true, "rearm": true },
                { "id": "00000000-0000-0000-0000-00000000000a", "base": "EUR", "quote": "GBP", "direction": "Above", "threshold": 1.1, "isEnabled": true, "rearm": true },
                { "id": "00000000-0000-0000-0000-00000000000b", "base": "EUR", "quote": "EUR", "direction": "Above", "threshold": 1.1, "isEnabled": true, "rearm": true },
                { "id": "00000000-0000-0000-0000-00000000000c", "base": "EUR", "quote": "JPY", "direction": "Below", "threshold": -5, "isEnabled": true, "rearm": true },
                { "id": "00000000-0000-0000-0000-00000000000d", "quote": "JPY", "direction": "Below", "threshold": 150, "isEnabled": true, "rearm": true },
                null
              ]
            }
            """;
        await File.WriteAllTextAsync(temp.File("alerts.json"), json, TestContext.Current.CancellationToken);

        var alerts = await store.LoadAsync(TestContext.Current.CancellationToken);

        var alert = Assert.Single(alerts);
        Assert.Equal("USD", alert.Quote);
        Assert.Equal("EUR", alert.Base);
        Assert.False(File.Exists(store.BackupPath));
    }

    [Fact]
    public async Task MoreThanFiftyEntries_KeepsFirstFifty()
    {
        using var temp = new TempDirectory();
        var store = CreateStore(temp);
        var ct = TestContext.Current.CancellationToken;
        var fifty = Enumerable.Range(0, AlertValidator.MaxAlerts).Select(_ => Alert()).ToList();
        await store.SaveAsync(fifty, ct);
        string json = await File.ReadAllTextAsync(temp.File("alerts.json"), ct);
        string extra = $$"""{ "id": "{{Guid.NewGuid()}}", "base": "EUR", "quote": "USD", "direction": "Above", "threshold": 1, "isEnabled": true, "rearm": true },""";
        await File.WriteAllTextAsync(temp.File("alerts.json"), json.Replace("\"alerts\": [", "\"alerts\": [" + extra), ct);

        var loaded = await store.LoadAsync(ct);

        Assert.Equal(AlertValidator.MaxAlerts, loaded.Count);
    }

    [Fact]
    public async Task NullAlertsArray_LoadsEmptyWithoutBackup()
    {
        using var temp = new TempDirectory();
        var store = CreateStore(temp);
        await File.WriteAllTextAsync(temp.File("alerts.json"), """{ "version": 1, "alerts": null }""",
            TestContext.Current.CancellationToken);

        Assert.Empty(await store.LoadAsync(TestContext.Current.CancellationToken));
        Assert.False(File.Exists(store.BackupPath));
    }

    [Fact]
    public async Task WithLock_ReturnsActionResult()
    {
        using var temp = new TempDirectory();

        int result = await CreateStore(temp).WithLockAsync(_ => Task.FromResult(42), TestContext.Current.CancellationToken);

        Assert.Equal(42, result);
    }

    [Fact]
    public async Task WithLock_SerializesConcurrentCycles()
    {
        using var temp = new TempDirectory();
        string lockName = UniqueLockName();
        var app = new AlertStore(temp.File("alerts.json"), lockName);
        var task = new AlertStore(temp.File("alerts.json"), lockName);
        var ct = TestContext.Current.CancellationToken;
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        bool secondEntered = false;

        var first = app.WithLockAsync(async _ =>
        {
            entered.SetResult();
            await release.Task;
            return Volatile.Read(ref secondEntered);
        }, ct);
        await entered.Task.WaitAsync(ct);

        var second = task.WithLockAsync(_ =>
        {
            Volatile.Write(ref secondEntered, true);
            return Task.FromResult(true);
        }, ct);
        await Task.Delay(200, ct);
        Assert.False(second.IsCompleted);

        release.SetResult();

        Assert.False(await first);
        Assert.True(await second);
    }

    [Fact]
    public async Task WithLock_HeldTooLong_ThrowsTimeout()
    {
        using var temp = new TempDirectory();
        string lockName = UniqueLockName();
        var holder = new AlertStore(temp.File("alerts.json"), lockName);
        var waiter = new AlertStore(temp.File("alerts.json"), lockName, TimeSpan.FromMilliseconds(100));
        var ct = TestContext.Current.CancellationToken;
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var held = holder.WithLockAsync(async _ => { entered.SetResult(); await release.Task; return 0; }, ct);
        await entered.Task.WaitAsync(ct);

        await Assert.ThrowsAsync<TimeoutException>(() => waiter.WithLockAsync(_ => Task.FromResult(0), ct));

        release.SetResult();
        await held;
    }

    [Fact]
    public async Task WithLock_CanceledWhileWaiting_ThrowsOperationCanceled()
    {
        using var temp = new TempDirectory();
        string lockName = UniqueLockName();
        var holder = new AlertStore(temp.File("alerts.json"), lockName);
        var waiter = new AlertStore(temp.File("alerts.json"), lockName);
        var ct = TestContext.Current.CancellationToken;
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var cts = new CancellationTokenSource();

        var held = holder.WithLockAsync(async _ => { entered.SetResult(); await release.Task; return 0; }, ct);
        await entered.Task.WaitAsync(ct);

        var waiting = waiter.WithLockAsync(_ => Task.FromResult(0), cts.Token);
        cts.CancelAfter(50);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);

        release.SetResult();
        await held;
    }

    [Fact]
    public async Task WithLock_ActionThrows_ReleasesLock()
    {
        using var temp = new TempDirectory();
        var store = CreateStore(temp, TimeSpan.FromSeconds(2));
        var ct = TestContext.Current.CancellationToken;

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => store.WithLockAsync<int>(_ => throw new InvalidOperationException(), ct));

        Assert.Equal(1, await store.WithLockAsync(_ => Task.FromResult(1), ct));
    }

    [Fact]
    public async Task WithLock_AbandonedMutex_IsTakenOver()
    {
        using var temp = new TempDirectory();
        string lockName = UniqueLockName();
        var thread = new Thread(() =>
        {
            var mutex = new Mutex(initiallyOwned: false, lockName);
            mutex.WaitOne();
            // Thread ends without ReleaseMutex: the mutex becomes abandoned.
        });
        thread.Start();
        thread.Join();

        var store = new AlertStore(temp.File("alerts.json"), lockName, TimeSpan.FromSeconds(2));

        Assert.Equal(7, await store.WithLockAsync(_ => Task.FromResult(7), TestContext.Current.CancellationToken));
    }
}
