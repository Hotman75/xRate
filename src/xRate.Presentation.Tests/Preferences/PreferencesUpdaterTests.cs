using xRate.Core.Settings;
using xRate.Core.Tests.TestUtilities;
using xRate.Presentation.Preferences;
using xRate.Presentation.Tests.Fakes;

namespace xRate.Presentation.Tests.Preferences;

public class PreferencesUpdaterTests
{
    private static readonly DateTimeOffset Start = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static (FakePreferencesService Prefs, PreferencesUpdater Updater) Create(TimeSpan delay, AppPreferences? initial = null)
    {
        var prefs = new FakePreferencesService(initial);
        return (prefs, new PreferencesUpdater(prefs, new ManualTimeProvider(Start), delay));
    }

    [Fact]
    public async Task UpdateAsync_SeveralUpdates_AreWrittenOnceInOrder()
    {
        var (prefs, updater) = Create(TimeSpan.FromHours(1));

        _ = updater.UpdateAsync(p => p.LastAmountText = "1", Ct);
        _ = updater.UpdateAsync(p => p.LastAmountText += "2", Ct);
        var last = updater.UpdateAsync(p => p.Theme = AppTheme.Dark, Ct);

        Assert.Equal(0, prefs.SaveCount);
        Assert.True(updater.HasPendingChanges);

        await updater.FlushAsync();
        await last;

        Assert.Equal(1, prefs.SaveCount);
        Assert.False(updater.HasPendingChanges);
        Assert.Equal("12", prefs.Current.LastAmountText);
        Assert.Equal(AppTheme.Dark, prefs.Current.Theme);
    }

    [Fact]
    public async Task UpdateAsync_DoesNotMutateCurrentBeforeSaving()
    {
        var initial = new AppPreferences { LastAmountText = "5" };
        var (prefs, updater) = Create(TimeSpan.FromHours(1), initial);

        _ = updater.UpdateAsync(p => p.LastAmountText = "6", Ct);
        Assert.Equal("5", initial.LastAmountText);

        await updater.FlushAsync();

        Assert.Equal("5", initial.LastAmountText);
        Assert.NotSame(initial, prefs.Current);
        Assert.Equal("6", prefs.Current.LastAmountText);
    }

    [Fact]
    public async Task Flush_RereadsPreferencesBeforeApplying()
    {
        var (prefs, updater) = Create(TimeSpan.FromHours(1));
        _ = updater.UpdateAsync(p => p.LastAmountText = "42", Ct);

        // Write by the extension during the wait.
        prefs.ReplaceExternally(new AppPreferences { Favorites = ["USD", "GBP"], ShowSparklines = false });
        await updater.FlushAsync();

        Assert.Equal("42", prefs.Current.LastAmountText);
        Assert.Equal(["USD", "GBP"], prefs.Current.Favorites);
        Assert.False(prefs.Current.ShowSparklines);
    }

    [Fact]
    public async Task Flush_ExternalWriteNotYetSeenByCurrent_IsMergedNotOverwritten()
    {
        var initial = new AppPreferences { SourceCurrency = "EUR", Favorites = ["USD"], SelectedFavorite = "USD" };
        var (prefs, updater) = Create(TimeSpan.FromHours(1), initial);
        _ = updater.UpdateAsync(p => p.LastAmountText = "42", Ct); // batched write pending

        // The extension adds a favorite; Current (reread limited to 1/s) has not seen it yet.
        prefs.WriteOnDiskUnnoticed(new AppPreferences { SourceCurrency = "EUR", Favorites = ["USD", "JPY"], SelectedFavorite = "USD" });
        Assert.Equal(["USD"], prefs.Current.Favorites);

        await updater.FlushAsync();

        // Merge: the pending mutation is replayed on the reread state (ReadLatest), the external favorite is kept.
        Assert.True(prefs.ReadLatestCount >= 1);
        Assert.Equal(1, prefs.SaveCount);
        Assert.Equal(["USD", "JPY"], prefs.Saved[^1].Favorites);
        Assert.Equal("42", prefs.Saved[^1].LastAmountText);
    }

    [Fact]
    public async Task Copy_KeepsNestedObjects()
    {
        var initial = new AppPreferences
        {
            MainPlacement = new WindowPlacement { X = 10, Y = 20, Width = 440, Height = 744 },
            Compact = new CompactPreferences { RowCount = 3 },
            QuickConvertHotkey = new QuickConvertHotkeyPreferences { Enabled = true, Modifiers = HotkeyModifiers.Control | HotkeyModifiers.Shift, Key = 'Q' },
            ChartRange = xRate.Core.History.HistoryRange.Year,
        };
        var (prefs, updater) = Create(TimeSpan.Zero, initial);

        await updater.UpdateAsync(p => p.UseWindowsAccent = true, Ct);

        var saved = prefs.Current;
        Assert.True(saved.UseWindowsAccent);
        Assert.Equal(440, saved.MainPlacement!.Width);
        Assert.Equal(3, saved.Compact.RowCount);
        Assert.True(saved.QuickConvertHotkey.Enabled);
        Assert.Equal(HotkeyModifiers.Control | HotkeyModifiers.Shift, saved.QuickConvertHotkey.Modifiers);
        Assert.Equal('Q', saved.QuickConvertHotkey.Key);
        Assert.Equal(xRate.Core.History.HistoryRange.Year, saved.ChartRange);
        Assert.NotSame(initial.Compact, saved.Compact);
        Assert.NotSame(initial.QuickConvertHotkey, saved.QuickConvertHotkey);
    }

    [Fact]
    public async Task UpdateAsync_ZeroDelay_CompletesAfterSave()
    {
        var (prefs, updater) = Create(TimeSpan.Zero);

        await updater.UpdateAsync(p => p.StayInTray = true, Ct);

        Assert.Equal(1, prefs.SaveCount);
        Assert.True(prefs.Current.StayInTray);
    }

    [Fact]
    public async Task UpdateAsync_RealDelay_GroupsQuickUpdates()
    {
        var prefs = new FakePreferencesService();
        var updater = new PreferencesUpdater(prefs, TimeProvider.System, TimeSpan.FromMilliseconds(300));

        var first = updater.UpdateAsync(p => p.LastAmountText = "1", Ct);
        var second = updater.UpdateAsync(p => p.IsChartExpanded = false, Ct);
        await Task.WhenAll(first, second).WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        Assert.Equal(1, prefs.SaveCount);
        Assert.Equal("1", prefs.Current.LastAmountText);
        Assert.False(prefs.Current.IsChartExpanded);
    }

    [Fact]
    public async Task UpdateAsync_FailingMutation_OthersAreStillSaved()
    {
        var (prefs, updater) = Create(TimeSpan.FromHours(1));

        var failing = updater.UpdateAsync(_ => throw new InvalidOperationException("boom"), Ct);
        _ = updater.UpdateAsync(p => p.LastAmountText = "7", Ct);
        await updater.FlushAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => failing);
        Assert.Equal(1, prefs.SaveCount);
        Assert.Equal("7", prefs.Current.LastAmountText);
    }

    [Fact]
    public async Task UpdateAsync_AfterFlush_StartsNewBatch()
    {
        var (prefs, updater) = Create(TimeSpan.FromHours(1));

        _ = updater.UpdateAsync(p => p.LastAmountText = "1", Ct);
        await updater.FlushAsync();
        _ = updater.UpdateAsync(p => p.LastAmountText = "2", Ct);
        await updater.FlushAsync();

        Assert.Equal(2, prefs.SaveCount);
        Assert.Equal("2", prefs.Current.LastAmountText);
    }

    [Fact]
    public async Task FlushAsync_NothingPending_DoesNotSave()
    {
        var (prefs, updater) = Create(TimeSpan.FromHours(1));

        await updater.FlushAsync();

        Assert.Equal(0, prefs.SaveCount);
    }

    [Fact]
    public async Task DisposeAsync_FlushesThenRejectsUpdates()
    {
        var (prefs, updater) = Create(TimeSpan.FromHours(1));
        _ = updater.UpdateAsync(p => p.LastAmountText = "9", Ct);

        await updater.DisposeAsync();

        Assert.Equal("9", prefs.Current.LastAmountText);
        Assert.Throws<ObjectDisposedException>(() => { _ = updater.UpdateAsync(p => p.LastAmountText = "10", Ct); });
    }
}
