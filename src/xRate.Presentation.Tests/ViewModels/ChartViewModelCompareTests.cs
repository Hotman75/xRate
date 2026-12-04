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
/// Mode Compare de la carte graphe (docs/v2/RETOURS-TESTS.md §1.2) : toutes les devises affichées dans l'ordre de la
/// liste, 4 courbes au plus, bascule par les puces seulement, statistiques masquées.
/// </summary>
public sealed class ChartViewModelCompareTests : IDisposable
{
    private static readonly CurrencyCode Eur = CurrencyCode.Parse("EUR");
    private static readonly string[] Priced = ["USD", "GBP", "JPY", "CHF", "CAD", "BRL"];

    private readonly IDisposable _culture = UserCulture.Override(CultureInfo.GetCultureInfo("en-US"));
    private readonly FakeBoardController _board = new(State(null, "USD", "GBP", "JPY"));
    private readonly StubHistoryService _history = new();
    private readonly StubPreferences _preferences = new();
    private readonly FakeHistoryRangeService _ranges = new();
    private readonly FakeFileDialogs _files = new();
    private readonly TimerTimeProvider _clock = new(new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero));

    public ChartViewModelCompareTests()
    {
        foreach (var code in Priced)
        {
            _history.Add("EUR", code, HistoryRange.Month, 1.0, 1.1, 1.2);
            _ranges.Add("EUR", code, HistoryDetail.Chart, 1.0, 1.1, 1.2);
        }
        _ranges.Add("EUR", "USD", HistoryDetail.Full, 1.0, 1.1, 1.2);
    }

    public void Dispose() => _culture.Dispose();

    /// <summary>Tableau EUR ; un code préfixé de « ~ » est une devise temporaire.</summary>
    private static BoardState State(string? selected, params string[] codes) => new(
        Eur, "1", 1, AmountDriver.Source,
        codes.Select(c => new FavoriteQuote(StubCurrencyCatalog.Info(c.TrimStart('~'), c.TrimStart('~')), null, null, null, null)
        {
            IsTemporary = c.StartsWith('~'),
        }).ToArray(),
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

    private static CompareChipViewModel Chip(ChartViewModel vm, string code) => vm.CompareChips.Single(c => c.Code == code);

    [Fact]
    public async Task ToggleCompare_DisabledWithFewerThanTwoCurrencies()
    {
        _board.Publish(State(null, "USD"));
        using var vm = await LoadedAsync();

        Assert.False(vm.CanToggleCompare);
        Assert.False(vm.ToggleCompareCommand.CanExecute(null));
        Assert.False(vm.IsCompare);
        Assert.Empty(vm.CompareChips);
    }

    [Fact]
    public async Task ToggleCompare_SavesTheMode_AndShowsEveryCurrencyInListOrder()
    {
        using var vm = await LoadedAsync();
        Assert.True(vm.CanToggleCompare);
        Assert.Empty(vm.CompareChips);

        await vm.ToggleCompareCommand.ExecuteAsync(null);

        Assert.True(vm.IsCompare);
        Assert.True(_preferences.Current.IsChartCompare);
        Assert.Null(_preferences.Current.CompareSelection); // no preselection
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

        Assert.Equal(["USD", "GBP", "JPY"], vm.CompareChips.Select(c => c.Code));
        Assert.Equal([1, 2, 3], vm.CompareChips.Select(c => c.Slot));
        Assert.All(vm.CompareChips, c => Assert.True(c.IsActive));
        Assert.Same(vm.Comparison.Series2, Chip(vm, "GBP").Series);
        Assert.False(vm.IsCompareLimitHintVisible);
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
        Assert.Empty(vm.CompareChips);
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
    public async Task Chip_TurnsACurveOffThenOn()
    {
        using var vm = await LoadedAsync();
        await vm.ToggleCompareCommand.ExecuteAsync(null);

        await Chip(vm, "GBP").ToggleCommand.ExecuteAsync(null);

        Assert.Equal(["USD", "JPY"], _preferences.Current.CompareSelection);
        Assert.Equal(["USD", "JPY"], vm.Comparison.Codes);
        Assert.False(Chip(vm, "GBP").IsActive);
        Assert.Equal(0, Chip(vm, "GBP").Slot);
        Assert.Null(Chip(vm, "GBP").Series);
        Assert.True(Chip(vm, "GBP").CanToggle);
        Assert.Equal(2, Chip(vm, "JPY").Slot); // color by rank among the active curves

        await Chip(vm, "GBP").ToggleCommand.ExecuteAsync(null);
        Assert.Equal(["USD", "GBP", "JPY"], vm.Comparison.Codes);
    }

    [Fact]
    public async Task ToggleComparedCommand_UsesTheSameRules()
    {
        using var vm = await LoadedAsync();
        await vm.ToggleCompareCommand.ExecuteAsync(null);

        await vm.ToggleComparedCommand.ExecuteAsync("JPY");

        Assert.Equal(["USD", "GBP"], vm.Comparison.Codes);
    }

    [Fact]
    public async Task LastActiveChip_IsLocked_AndItsClickIsRefused()
    {
        _preferences.Current.CompareSelection = ["GBP"];
        using var vm = await LoadedAsync();
        await vm.ToggleCompareCommand.ExecuteAsync(null);

        var gbp = Chip(vm, "GBP");
        Assert.True(gbp.IsLocked);
        Assert.True(gbp.CanToggle); // enabled: the view shows the tooltip and gives IsChecked back
        Assert.Equal("At least one curve stays on.", gbp.HelpText);

        await gbp.ToggleCommand.ExecuteAsync(null);

        Assert.True(gbp.IsActive);
        Assert.Equal(["GBP"], vm.Comparison.Codes);
        Assert.Equal(["GBP"], _preferences.Current.CompareSelection);
    }

    [Fact]
    public async Task MoreThanFourCurrencies_HintShown_FollowingChipsDisabled()
    {
        _board.Publish(State(null, "USD", "GBP", "JPY", "CHF", "CAD"));
        using var vm = await LoadedAsync();
        await vm.ToggleCompareCommand.ExecuteAsync(null);

        Assert.True(vm.IsCompareLimitHintVisible);
        Assert.Equal("Up to 4 curves at a time. Turn one off to show another.", vm.CompareLimitHint);
        Assert.Equal(["USD", "GBP", "JPY", "CHF"], vm.Comparison.Codes);
        var cad = Chip(vm, "CAD");
        Assert.False(cad.IsActive);
        Assert.False(cad.CanToggle);
        Assert.False(cad.ToggleCommand.CanExecute(null));
        Assert.Equal(vm.CompareLimitHint, cad.HelpText);

        await Chip(vm, "GBP").ToggleCommand.ExecuteAsync(null);

        Assert.True(cad.CanToggle);
        Assert.Empty(cad.HelpText);
        Assert.Equal(["USD", "JPY", "CHF"], vm.Comparison.Codes); // CAD does not come in by itself

        await cad.ToggleCommand.ExecuteAsync(null);
        Assert.Equal(["USD", "JPY", "CHF", "CAD"], vm.Comparison.Codes);
        Assert.False(Chip(vm, "GBP").CanToggle);
    }

    [Fact]
    public async Task TemporaryCurrency_HasAChip_ToggledWithoutWriting()
    {
        _board.Publish(State(null, "~BRL", "USD", "GBP"));
        using var vm = await LoadedAsync();
        await vm.ToggleCompareCommand.ExecuteAsync(null);
        Assert.Equal(["BRL", "USD", "GBP"], vm.Comparison.Codes);
        Assert.Equal("BRL", vm.CompareChips[0].Code);

        await Chip(vm, "BRL").ToggleCommand.ExecuteAsync(null);

        Assert.Equal(["USD", "GBP"], vm.Comparison.Codes);
        Assert.Null(_preferences.Current.CompareSelection);
        Assert.False(Chip(vm, "BRL").IsActive);
    }

    [Fact]
    public async Task SelectionChange_DoesNotChangeTheCurves()
    {
        using var vm = await LoadedAsync();
        await vm.ToggleCompareCommand.ExecuteAsync(null);
        await Chip(vm, "JPY").ToggleCommand.ExecuteAsync(null);

        _board.Publish(State("JPY", "USD", "GBP", "JPY"));

        Assert.Equal(["USD", "GBP"], vm.Comparison.Codes);
        Assert.False(Chip(vm, "JPY").IsActive);
    }

    [Fact]
    public async Task Chips_FollowTheList_InPlace()
    {
        using var vm = await LoadedAsync();
        await vm.ToggleCompareCommand.ExecuteAsync(null);
        var usd = Chip(vm, "USD");

        _board.Publish(State(null, "GBP", "USD", "CHF"));

        Assert.Equal(["GBP", "USD", "CHF"], vm.CompareChips.Select(c => c.Code));
        Assert.Same(usd, Chip(vm, "USD"));
        Assert.Equal(["GBP", "USD", "CHF"], vm.Comparison.Codes);
        Assert.Equal(2, usd.Slot);
    }

    [Fact]
    public async Task CurrencyRemoved_BelowTwo_LeavesTheCompareChart()
    {
        using var vm = await LoadedAsync();
        await vm.ToggleCompareCommand.ExecuteAsync(null);

        _board.Publish(State(null, "USD"));

        Assert.False(vm.IsCompare);
        Assert.False(vm.CanToggleCompare);
        Assert.Empty(vm.CompareChips);
        Assert.True(_preferences.Current.IsChartCompare); // The choice is kept for later.
    }

    [Fact]
    public async Task ExternalPreferences_TurnTheCompareModeOn()
    {
        using var vm = await LoadedAsync();

        _preferences.ChangeExternally(p =>
        {
            p.IsChartCompare = true;
            p.CompareSelection = ["JPY", "USD"];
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

        await session.SetCompareAsync(true);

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
