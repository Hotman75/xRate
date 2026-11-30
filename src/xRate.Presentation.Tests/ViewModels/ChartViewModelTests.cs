using xRate.Core.Board;
using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Presentation.Board;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.ViewModels;

namespace xRate.Presentation.Tests.ViewModels;

public class ChartViewModelTests
{
    private static readonly CurrencyCode Eur = CurrencyCode.Parse("EUR");
    private static readonly CurrencyCode Usd = CurrencyCode.Parse("USD");
    private static readonly CurrencyCode Gbp = CurrencyCode.Parse("GBP");

    private readonly FakeBoardController _board = new(State(Eur, null, "USD", "GBP"));
    private readonly StubHistoryService _history = new();
    private readonly StubPreferences _preferences = new();

    private static BoardState State(CurrencyCode source, CurrencyCode? selected, params string[] favorites) => new(
        source, "1", 1, AmountDriver.Source,
        favorites.Select(f => new FavoriteQuote(StubCurrencyCatalog.Info(f, f), null, null, null, null)).ToArray(),
        selected, null);

    private ChartViewModel Create()
    {
        var vm = new ChartViewModel(_board, _history, _preferences, _preferences.UpdateAsync, new ImmediateDispatcher());
        vm.Resize(300, 140);
        return vm;
    }

    [Fact]
    public void Ctor_NoSelection_UsesFirstFavoriteAndPreferences()
    {
        _preferences.Current.ChartRange = HistoryRange.Year;
        _preferences.Current.IsChartExpanded = false;

        using var vm = Create();

        Assert.Equal(Eur, vm.Base);
        Assert.Equal(Usd, vm.Quote);
        Assert.Equal(HistoryRange.Year, vm.Range);
        Assert.False(vm.IsExpanded);
        Assert.True(vm.IsVisible);
        Assert.False(vm.IsContentVisible);
    }

    [Fact]
    public async Task LoadAsync_Visible_BuildsLayoutAndTrend()
    {
        _history.Add("EUR", "USD", HistoryRange.Month, 1.0, 1.1, 1.2);
        using var vm = Create();

        await vm.LoadAsync();

        Assert.Equal(["EUR/USD/Month"], _history.Calls);
        Assert.True(vm.HasData);
        Assert.Equal(3, vm.Layout.Samples.Count);
        Assert.Equal(300, vm.Layout.Width);
        Assert.NotNull(vm.Trend);
        Assert.Equal(20, vm.Trend!.Value.ChangePercent, 6);
        Assert.False(vm.IsLoading);
        Assert.False(vm.IsStale);
    }

    [Fact]
    public async Task LoadAsync_AlreadyLoaded_DoesNotFetchAgainUntilReload()
    {
        _history.Add("EUR", "USD", HistoryRange.Month, 1.0, 1.1);
        using var vm = Create();

        await vm.LoadAsync();
        await vm.LoadAsync();
        await vm.ReloadAsync();

        Assert.Equal(2, _history.Calls.Count);
    }

    [Fact]
    public async Task LoadAsync_StaleSeries_ExposesIsStale()
    {
        _history.AddStale("EUR", "USD", HistoryRange.Month, 1.0, 1.1);
        using var vm = Create();

        await vm.LoadAsync();

        Assert.True(vm.IsStale);
    }

    [Fact]
    public async Task LoadAsync_NoData_EmptyLayout()
    {
        using var vm = Create();

        await vm.LoadAsync();

        Assert.False(vm.HasData);
        Assert.Null(vm.Trend);
        Assert.Null(vm.Series);
    }

    [Fact]
    public async Task LoadAsync_ChartDisabled_NoFetchAndHidden()
    {
        _preferences.Current.ShowHistoryChart = false;
        using var vm = Create();

        await vm.LoadAsync();

        Assert.Empty(_history.Calls);
        Assert.False(vm.IsVisible);
        Assert.False(vm.IsContentVisible);
    }

    [Fact]
    public async Task ToggleExpanded_FromCollapsed_LoadsAndPersists()
    {
        _preferences.Current.IsChartExpanded = false;
        _history.Add("EUR", "USD", HistoryRange.Month, 1.0, 1.1);
        using var vm = Create();
        await vm.LoadAsync();
        Assert.Empty(_history.Calls);

        await vm.ToggleExpandedCommand.ExecuteAsync(null);

        Assert.True(vm.IsExpanded);
        Assert.True(_preferences.Current.IsChartExpanded);
        Assert.Equal(1, _preferences.UpdateCount);
        Assert.True(vm.HasData);
    }

    [Fact]
    public async Task SelectRange_NewRange_PersistsAndLoads()
    {
        _history.Add("EUR", "USD", HistoryRange.Month, 1.0, 1.1);
        _history.Add("EUR", "USD", HistoryRange.FiveYears, 0.9, 1.0, 1.1, 1.2);
        using var vm = Create();
        await vm.LoadAsync();

        await vm.SelectRangeCommand.ExecuteAsync(HistoryRange.FiveYears);

        Assert.Equal(HistoryRange.FiveYears, vm.Range);
        Assert.Equal(HistoryRange.FiveYears, _preferences.Current.ChartRange);
        Assert.Equal(["EUR/USD/Month", "EUR/USD/FiveYears"], _history.Calls);
        Assert.Equal(4, vm.Layout.Samples.Count);
    }

    [Fact]
    public async Task SelectRange_SameRange_DoesNothing()
    {
        using var vm = Create();

        await vm.SelectRangeCommand.ExecuteAsync(HistoryRange.Month);

        Assert.Equal(0, _preferences.UpdateCount);
    }

    [Fact]
    public async Task SelectRange_WriteFails_KeepsRangeForSession()
    {
        _preferences.UpdateFailure = new IOException("disk full");
        using var vm = Create();

        await vm.SelectRangeCommand.ExecuteAsync(HistoryRange.Week);

        Assert.Equal(HistoryRange.Week, vm.Range);
        Assert.Equal(HistoryRange.Month, _preferences.Current.ChartRange);
    }

    [Fact]
    public async Task BoardSelectionChanged_LoadsNewPair()
    {
        _history.Add("EUR", "USD", HistoryRange.Month, 1.0, 1.1);
        _history.Add("EUR", "GBP", HistoryRange.Month, 0.8, 0.85, 0.9);
        using var vm = Create();
        await vm.LoadAsync();

        _board.Publish(State(Eur, Gbp, "USD", "GBP"));

        Assert.Equal(Gbp, vm.Quote);
        Assert.Equal("EUR/GBP/Month", _history.Calls[^1]);
        Assert.Equal(3, vm.Layout.Samples.Count);
    }

    [Fact]
    public async Task BoardStateChanged_SamePair_NoReload()
    {
        _history.Add("EUR", "USD", HistoryRange.Month, 1.0, 1.1);
        using var vm = Create();
        await vm.LoadAsync();

        _board.Publish(State(Eur, Usd, "USD", "GBP") with { SourceText = "5" });

        Assert.Single(_history.Calls);
        Assert.True(vm.HasData);
    }

    [Fact]
    public void BoardWithoutFavorites_Hidden()
    {
        _board.Publish(State(Eur, null));
        using var vm = Create();

        Assert.Null(vm.Quote);
        Assert.False(vm.IsVisible);
    }

    [Fact]
    public async Task PairChangedDuringLoad_OnlyLatestApplied()
    {
        _history.Add("EUR", "USD", HistoryRange.Month, 1.0, 1.1);
        _history.Add("EUR", "GBP", HistoryRange.Month, 0.8, 0.85, 0.9);
        using var vm = Create();
        var gate = new TaskCompletionSource();
        _history.Gate = gate;

        var first = vm.LoadAsync();
        Assert.True(vm.IsLoading);
        _board.Publish(State(Eur, Gbp, "USD", "GBP"));
        var second = vm.LoadAsync();
        gate.SetResult();
        await first;
        await second;

        Assert.Equal(Gbp, vm.Series?.Quote);
        Assert.Equal(3, vm.Layout.Samples.Count);
        Assert.False(vm.IsLoading);
    }

    [Fact]
    public async Task LoadAsync_UnexpectedException_StopsLoadingAndRetriesLater()
    {
        _history.Add("EUR", "USD", HistoryRange.Month, 1.0, 1.1);
        _history.Failure = new InvalidOperationException("boom");
        using var vm = Create();

        await vm.LoadAsync();

        Assert.False(vm.IsLoading);
        Assert.False(vm.HasData);
        Assert.Null(vm.Series);

        _history.Failure = null;
        await vm.LoadAsync();

        Assert.Equal(2, _history.Calls.Count);
        Assert.True(vm.HasData);
        Assert.False(vm.IsLoading);
    }

    [Fact]
    public async Task PreferencesChangedExternally_HidesChart()
    {
        using var vm = Create();
        var changed = new List<string?>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        _preferences.ChangeExternally(p => p.ShowHistoryChart = false);
        await vm.LoadAsync();

        Assert.False(vm.IsVisible);
        Assert.Contains(nameof(ChartViewModel.IsVisible), changed);
        Assert.Empty(_history.Calls);
    }

    [Fact]
    public async Task Hover_ReadsNearestAndMovesWithKeyboard()
    {
        _history.Add("EUR", "USD", HistoryRange.Month, 1.0, 1.1, 1.2, 1.3);
        using var vm = Create();
        await vm.LoadAsync();

        vm.HoverAt(0);
        Assert.Equal(0, vm.Hover?.Index);
        Assert.True(vm.HasHover);

        vm.HoverAt(210);
        Assert.Equal(2, vm.Hover?.Index);
        Assert.Equal(1.2, vm.Hover!.Value.Sample.Rate, 6);

        vm.MoveHover(+5);
        Assert.Equal(3, vm.Hover?.Index);

        vm.ClearHover();
        Assert.False(vm.HasHover);

        vm.MoveHover(-1);
        Assert.Equal(3, vm.Hover?.Index);

        vm.HoverIndex(-4);
        Assert.Equal(0, vm.Hover?.Index);
    }

    [Fact]
    public async Task Resize_KeepsHoverIndexAndRescales()
    {
        _history.Add("EUR", "USD", HistoryRange.Month, 1.0, 1.1, 1.2);
        using var vm = Create();
        await vm.LoadAsync();
        vm.HoverIndex(1);

        vm.Resize(600, 200);

        Assert.Equal(600, vm.Layout.Width);
        Assert.Equal(1, vm.Hover?.Index);
        Assert.Equal(300, vm.Hover!.Value.Sample.Position.X, 6);
    }

    [Fact]
    public async Task Hover_EmptyLayout_Null()
    {
        using var vm = Create();
        await vm.LoadAsync();

        vm.HoverAt(10);
        vm.MoveHover(1);

        Assert.Null(vm.Hover);
    }

    [Fact]
    public async Task Dispose_StopsFollowingBoard()
    {
        var vm = Create();
        vm.Dispose();

        _board.Publish(State(Eur, Gbp, "USD", "GBP"));
        await vm.LoadAsync();

        Assert.Equal(Usd, vm.Quote);
        Assert.Empty(_history.Calls);
    }
}
