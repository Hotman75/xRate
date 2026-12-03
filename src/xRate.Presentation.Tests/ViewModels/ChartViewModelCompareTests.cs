using System.Globalization;
using xRate.Core.Board;
using xRate.Core.Currencies;
using xRate.Core.Helpers;
using xRate.Core.History;
using xRate.Presentation.Board;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.ViewModels;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>Phase 11 §3.4 : mode Compare de la carte graphe (bascule, préremplissage, séries, statistiques masquées).</summary>
public sealed class ChartViewModelCompareTests : IDisposable
{
    private static readonly CurrencyCode Eur = CurrencyCode.Parse("EUR");

    private readonly IDisposable _culture = UserCulture.Override(CultureInfo.GetCultureInfo("en-US"));
    private readonly FakeBoardController _board = new(State(null, "USD", "GBP", "JPY"));
    private readonly StubHistoryService _history = new();
    private readonly StubPreferences _preferences = new();
    private readonly FakeHistoryRangeService _ranges = new();
    private readonly FakeFileDialogs _files = new();
    private readonly TimerTimeProvider _clock = new(new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero));

    public ChartViewModelCompareTests()
    {
        foreach (var code in new[] { "USD", "GBP", "JPY" })
        {
            _history.Add("EUR", code, HistoryRange.Month, 1.0, 1.1, 1.2);
            _ranges.Add("EUR", code, HistoryDetail.Chart, 1.0, 1.1, 1.2);
        }
        _ranges.Add("EUR", "USD", HistoryDetail.Full, 1.0, 1.1, 1.2);
    }

    public void Dispose() => _culture.Dispose();

    private static BoardState State(string? selected, params string[] favorites) => new(
        Eur, "1", 1, AmountDriver.Source,
        favorites.Select(f => new FavoriteQuote(StubCurrencyCatalog.Info(f, f), null, null, null, null)).ToArray(),
        selected is null ? null : CurrencyCode.Parse(selected), null);

    private async Task<ChartViewModel> LoadedAsync(ComparisonSession? session = null)
    {
        var vm = new ChartViewModel(_board, _history, _preferences, _preferences.UpdateAsync, new ImmediateDispatcher(),
            _ranges, _files, false, _clock, comparison: session);
        vm.Resize(300, 140);
        await vm.LoadAsync();
        await vm.StatisticsTask;
        return vm;
    }

    [Fact]
    public async Task ToggleCompare_DisabledWithFewerThanTwoFavorites()
    {
        _board.Publish(State(null, "USD"));
        using var vm = await LoadedAsync();

        Assert.False(vm.CanToggleCompare);
        Assert.False(vm.ToggleCompareCommand.CanExecute(null));
        Assert.False(vm.IsCompare);
    }

    [Fact]
    public async Task ToggleCompare_SavesTheMode_AndPrefillsTheFollowingFavorites()
    {
        using var vm = await LoadedAsync();
        Assert.True(vm.CanToggleCompare);

        await vm.ToggleCompareCommand.ExecuteAsync(null);

        Assert.True(vm.IsCompare);
        Assert.True(_preferences.Current.IsChartCompare);
        Assert.Equal(["GBP", "JPY"], _preferences.Current.ComparedFavorites);
        Assert.Equal(["USD", "GBP", "JPY"], vm.Comparison.Codes);
        Assert.Equal("USD", vm.Comparison.Series1.Code);
        Assert.Equal("GBP", vm.Comparison.Series2.Code);
        Assert.Equal("JPY", vm.Comparison.Series3.Code);
        Assert.False(vm.Comparison.Series4.IsActive);
        Assert.True(vm.Comparison.HasData);
        Assert.Contains("EUR/GBP/Month", _history.Calls);
        Assert.Contains("EUR/JPY/Month", _history.Calls);
        // Series 1 comes from the series cache of the single chart.
        Assert.Single(_history.Calls, c => c == "EUR/USD/Month");
        Assert.True(vm.CanAddToComparison);
        Assert.Empty(vm.CompareCandidates);
    }

    [Fact]
    public async Task CompareMode_HidesStatisticsAndExport_ThenBringsThemBack()
    {
        using var vm = await LoadedAsync();
        Assert.True(vm.HasStatistics);
        Assert.True(vm.IsExportAvailable);

        await vm.ToggleCompareCommand.ExecuteAsync(null);

        Assert.False(vm.HasStatistics);
        Assert.False(vm.IsExportAvailable);
        Assert.False(vm.ExportCsvCommand.CanExecute(null));

        await vm.ToggleCompareCommand.ExecuteAsync(null);
        await vm.StatisticsTask;

        Assert.False(vm.IsCompare);
        Assert.False(_preferences.Current.IsChartCompare);
        Assert.True(vm.HasStatistics);
        Assert.True(vm.IsExportAvailable);
        Assert.Equal(3, vm.Layout.Samples.Count);
        Assert.False(vm.Comparison.Series1.IsActive);
    }

    [Fact]
    public async Task CompareMode_FollowsTheZoomWindow()
    {
        using var vm = await LoadedAsync();
        await vm.ToggleCompareCommand.ExecuteAsync(null);

        await vm.ZoomToDatesAsync(new DateOnly(2026, 11, 10), new DateOnly(2026, 11, 20));

        Assert.Contains("EUR/GBP/2026-11-10/2026-11-20/Chart", _ranges.Calls);
        Assert.Contains("EUR/JPY/2026-11-10/2026-11-20/Chart", _ranges.Calls);
        Assert.True(vm.Comparison.HasData);
    }

    [Fact]
    public async Task CompareMode_FollowsTheRange()
    {
        _history.Add("EUR", "USD", HistoryRange.Year, 1.0, 1.1);
        _history.Add("EUR", "GBP", HistoryRange.Year, 1.0, 1.1);
        using var vm = await LoadedAsync();
        await vm.ToggleCompareCommand.ExecuteAsync(null);

        await vm.SelectRangeCommand.ExecuteAsync(HistoryRange.Year);

        Assert.Contains("EUR/GBP/Year", _history.Calls);
        Assert.Contains("EUR/JPY/Year", _history.Calls);
        Assert.True(vm.Comparison.Series3.IsUnavailable);
        Assert.Equal("unavailable", vm.Comparison.Series3.StatusText);
    }

    [Fact]
    public async Task ToggleCompared_RemovesThenAddsASeries()
    {
        using var vm = await LoadedAsync();
        await vm.ToggleCompareCommand.ExecuteAsync(null);

        await vm.ToggleComparedCommand.ExecuteAsync("JPY");

        Assert.Equal(["GBP"], _preferences.Current.ComparedFavorites);
        Assert.Equal(["USD", "GBP"], vm.Comparison.Codes);
        Assert.Equal(["JPY"], vm.CompareCandidates);
        Assert.True(vm.CanAddToComparison);

        await vm.ToggleComparedCommand.ExecuteAsync("JPY");
        Assert.Equal(["USD", "GBP", "JPY"], vm.Comparison.Codes);
    }

    [Fact]
    public async Task ChipRemove_RemovesItsSeries_SeriesOneIsLocked()
    {
        using var vm = await LoadedAsync();
        await vm.ToggleCompareCommand.ExecuteAsync(null);
        Assert.False(vm.Comparison.Series1.CanRemove);
        Assert.True(vm.Comparison.Series2.CanRemove);

        await vm.Comparison.Series2.RemoveCommand.ExecuteAsync(null);

        Assert.Equal(["JPY"], _preferences.Current.ComparedFavorites);
        Assert.Equal(["USD", "JPY"], vm.Comparison.Codes);
    }

    [Fact]
    public async Task SelectionChange_MovesSeriesOne()
    {
        using var vm = await LoadedAsync();
        await vm.ToggleCompareCommand.ExecuteAsync(null);

        _board.Publish(State("GBP", "USD", "GBP", "JPY"));

        Assert.Equal("GBP", vm.Comparison.Series1.Code);
        Assert.DoesNotContain("GBP", vm.Comparison.Codes.Skip(1));
    }

    [Fact]
    public async Task FavoriteRemoved_BelowTwo_LeavesTheCompareChart()
    {
        using var vm = await LoadedAsync();
        await vm.ToggleCompareCommand.ExecuteAsync(null);

        _board.Publish(State(null, "USD"));

        Assert.False(vm.IsCompare);
        Assert.False(vm.CanToggleCompare);
        Assert.True(_preferences.Current.IsChartCompare); // The choice is kept for later.
    }

    [Fact]
    public async Task ExternalPreferences_TurnTheCompareModeOn()
    {
        using var vm = await LoadedAsync();

        _preferences.ChangeExternally(p =>
        {
            p.IsChartCompare = true;
            p.ComparedFavorites = ["JPY"];
        });

        Assert.True(vm.IsCompare);
        Assert.Equal(["USD", "JPY"], vm.Comparison.Codes);
    }

    [Fact]
    public async Task HiddenChart_LeavesTheCompareMode_ThenBringsItBack()
    {
        using var vm = await LoadedAsync();
        await vm.ToggleCompareCommand.ExecuteAsync(null);
        Assert.True(vm.IsCompare);

        _preferences.ChangeExternally(p => p.ShowHistoryChart = false);
        Assert.False(vm.IsCompare);
        Assert.True(_preferences.Current.IsChartCompare); // The choice is kept for later.

        _preferences.ChangeExternally(p => p.ShowHistoryChart = true);
        Assert.True(vm.IsCompare);
    }

    [Fact]
    public async Task SharedSession_IsUsed()
    {
        var session = new ComparisonSession(_preferences, _preferences.UpdateAsync);
        using var vm = await LoadedAsync(session);

        await session.SetCompareAsync(true, ["USD", "GBP", "JPY"], "USD");

        Assert.True(vm.IsCompare);
    }

    [Fact]
    public async Task InvalidateSeriesCache_ComparisonFetchedAgain()
    {
        using var vm = await LoadedAsync();
        await vm.ToggleCompareCommand.ExecuteAsync(null);
        int before = _history.Calls.Count(c => c == "EUR/GBP/Month");

        vm.InvalidateSeriesCache();
        await vm.SelectRangeCommand.ExecuteAsync(HistoryRange.Year);
        await vm.SelectRangeCommand.ExecuteAsync(HistoryRange.Month);

        Assert.Equal(before + 1, _history.Calls.Count(c => c == "EUR/GBP/Month"));
    }
}
