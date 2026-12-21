using System.Globalization;
using xRate.Core.Board;
using xRate.Core.Currencies;
using xRate.Core.Helpers;
using xRate.Core.History;
using xRate.Presentation.Board;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.ViewModels;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>
/// Session series kept in memory (return to a pair or range without an empty state),
/// cleared on rates refresh, 150 ms delayed loading ring.
/// </summary>
public sealed class ChartViewModelCacheTests : IDisposable
{
    private static readonly CurrencyCode Eur = CurrencyCode.Parse("EUR");

    private readonly IDisposable _culture = UserCulture.Override(CultureInfo.GetCultureInfo("en-US"));
    private readonly FakeBoardController _board = new(State("USD", "GBP"));
    private readonly StubHistoryService _history = new();
    private readonly StubPreferences _preferences = new();
    private readonly FakeHistoryRangeService _ranges = new();
    private readonly FakeFileDialogs _files = new();
    private readonly TimerTimeProvider _clock = new(new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero));

    public ChartViewModelCacheTests()
    {
        _history.Add("EUR", "USD", HistoryRange.Month, 1.0, 1.1);
        _history.Add("EUR", "USD", HistoryRange.Year, 1.0, 1.1, 1.2);
        _history.Add("EUR", "GBP", HistoryRange.Month, 0.8, 0.9);
    }

    public void Dispose() => _culture.Dispose();

    private static BoardState State(params string[] favorites) => new(
        Eur, "1", 1, AmountDriver.Source,
        favorites.Select(f => new FavoriteQuote(StubCurrencyCatalog.Info(f, f), null, null, null, null)).ToArray(),
        null, null);

    private static BoardState Selected(string selected) => State("USD", "GBP") with { Selected = CurrencyCode.Parse(selected) };

    private ChartViewModel Create()
    {
        var vm = new ChartViewModel(_board, _history, _preferences, _preferences.UpdateAsync, new ImmediateDispatcher(),
            _ranges, _files, false, _clock);
        vm.Resize(300, 140);
        return vm;
    }

    private int CallsOf(string call) => _history.Calls.Count(c => c == call);

    [Fact]
    public async Task RangeRevisited_ShownAtOnce_WithoutFetching()
    {
        using var vm = Create();
        await vm.LoadAsync();
        await vm.SelectRangeCommand.ExecuteAsync(HistoryRange.Year);
        _history.Gate = new TaskCompletionSource(); // Any fetch would stay pending.

        await vm.SelectRangeCommand.ExecuteAsync(HistoryRange.Month);

        Assert.Equal(1, CallsOf("EUR/USD/Month"));
        Assert.False(vm.IsLoading);
        Assert.Equal(2, vm.Layout.Samples.Count);
    }

    [Fact]
    public async Task PairRevisited_ShownAtOnce_WithoutFetching()
    {
        using var vm = Create();
        await vm.LoadAsync();
        _board.Publish(Selected("GBP"));
        await vm.LoadAsync();
        Assert.Equal(1, CallsOf("EUR/GBP/Month"));

        _board.Publish(Selected("USD"));

        Assert.Equal(1, CallsOf("EUR/USD/Month"));
        Assert.Equal(2, vm.Layout.Samples.Count);
        Assert.Equal(1.1, vm.Layout.Samples[^1].Rate);
    }

    [Fact]
    public async Task ReloadAsync_FetchesAgain()
    {
        using var vm = Create();
        await vm.LoadAsync();

        await vm.ReloadAsync();

        Assert.Equal(2, CallsOf("EUR/USD/Month"));
    }

    [Fact]
    public async Task InvalidateSeriesCache_KeepsTheCurve_NextVisitFetches()
    {
        using var vm = Create();
        await vm.LoadAsync();
        await vm.SelectRangeCommand.ExecuteAsync(HistoryRange.Year);

        vm.InvalidateSeriesCache();

        Assert.Equal(3, vm.Layout.Samples.Count);
        await vm.SelectRangeCommand.ExecuteAsync(HistoryRange.Month);
        Assert.Equal(2, CallsOf("EUR/USD/Month"));
    }

    [Fact]
    public async Task LoadingIndicator_ShownAfter150Ms_Only()
    {
        using var vm = Create();
        _history.Gate = new TaskCompletionSource();

        var load = vm.LoadAsync();
        Assert.True(vm.IsLoading);
        Assert.False(vm.IsLoadingIndicatorVisible);

        _clock.Advance(TimeSpan.FromMilliseconds(149));
        Assert.False(vm.IsLoadingIndicatorVisible);
        _clock.Advance(TimeSpan.FromMilliseconds(1));
        Assert.True(vm.IsLoadingIndicatorVisible);

        _history.Gate.SetResult();
        await load;
        Assert.False(vm.IsLoading);
        Assert.False(vm.IsLoadingIndicatorVisible);
    }

    [Fact]
    public async Task FirstLoad_ShowsTheSkeleton_NotTheRefreshState()
    {
        using var vm = Create();
        _history.Gate = new TaskCompletionSource();

        var load = vm.LoadAsync();
        Assert.False(vm.IsSkeletonVisible); // Not before 150 ms.
        _clock.Advance(TimeSpan.FromMilliseconds(150));
        Assert.True(vm.IsSkeletonVisible);
        Assert.False(vm.IsRefreshing);

        _history.Gate.SetResult();
        await load;
        Assert.False(vm.IsSkeletonVisible);
        Assert.False(vm.IsRefreshing);
    }

    [Fact]
    public async Task RangeChange_KeepsTheCurve_InTheRefreshState()
    {
        using var vm = Create();
        await vm.LoadAsync();
        _history.Gate = new TaskCompletionSource();
        var changed = new List<string?>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        var load = vm.SelectRangeCommand.ExecuteAsync(HistoryRange.Year);
        _clock.Advance(TimeSpan.FromMilliseconds(150));

        Assert.True(vm.IsRefreshing);
        Assert.False(vm.IsSkeletonVisible);
        Assert.Equal(2, vm.Layout.Samples.Count); // Previous curve still drawn.
        Assert.Contains(nameof(ChartViewModel.IsRefreshing), changed);

        _history.Gate.SetResult();
        await load;
        Assert.False(vm.IsRefreshing);
        Assert.Equal(3, vm.Layout.Samples.Count);
    }

    [Fact]
    public async Task LoadingIndicator_FastLoad_NeverShown()
    {
        using var vm = Create();
        var shown = false;
        vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ChartViewModel.IsLoadingIndicatorVisible) && vm.IsLoadingIndicatorVisible) shown = true;
        };

        await vm.LoadAsync();
        _clock.Advance(TimeSpan.FromSeconds(1));

        Assert.False(shown);
        Assert.Equal(0, _clock.ActiveTimerCount);
    }

    [Fact]
    public async Task CacheInvalidator_ClearsTheCache_OnANewSync()
    {
        var rates = new FakeRatesService { LastSyncUtc = new DateTime(2026, 11, 30, 8, 0, 0, DateTimeKind.Utc) };
        using var vm = Create();
        using var invalidator = new ChartCacheInvalidator(rates, new ImmediateDispatcher(), vm);
        await vm.LoadAsync();
        await vm.SelectRangeCommand.ExecuteAsync(HistoryRange.Year);

        // Sync started, then finished without new rates: nothing cleared.
        rates.IsSyncing = true;
        rates.RaiseSyncStateChanged();
        rates.IsSyncing = false;
        rates.RaiseSyncStateChanged();
        await vm.SelectRangeCommand.ExecuteAsync(HistoryRange.Month);
        Assert.Equal(1, CallsOf("EUR/USD/Month"));

        // New rates: the next visit fetches again.
        rates.LastSyncUtc = new DateTime(2026, 11, 30, 9, 0, 0, DateTimeKind.Utc);
        rates.RaiseSyncStateChanged();
        await vm.SelectRangeCommand.ExecuteAsync(HistoryRange.Year);
        Assert.Equal(2, CallsOf("EUR/USD/Year"));
    }

    [Fact]
    public async Task CacheInvalidator_Disposed_StopsListening()
    {
        var rates = new FakeRatesService();
        using var vm = Create();
        var invalidator = new ChartCacheInvalidator(rates, new ImmediateDispatcher(), vm);
        await vm.LoadAsync();
        await vm.SelectRangeCommand.ExecuteAsync(HistoryRange.Year);

        invalidator.Dispose();
        rates.LastSyncUtc = new DateTime(2026, 11, 30, 9, 0, 0, DateTimeKind.Utc);
        rates.RaiseSyncStateChanged();
        await vm.SelectRangeCommand.ExecuteAsync(HistoryRange.Month);

        Assert.Equal(1, CallsOf("EUR/USD/Month"));
    }
}
