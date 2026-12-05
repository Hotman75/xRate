using System.Globalization;
using xRate.Core.Board;
using xRate.Core.Charting;
using xRate.Core.Currencies;
using xRate.Core.Helpers;
using xRate.Core.History;
using xRate.Presentation.Board;
using xRate.Presentation.Formatting;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.ViewModels;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>7d / 30d change pills of the chart legend.</summary>
public sealed class ChartViewModelChangeWindowsTests : IDisposable
{
    private static readonly CurrencyCode Eur = CurrencyCode.Parse("EUR");

    private readonly IDisposable _culture = UserCulture.Override(CultureInfo.GetCultureInfo("en-US"));
    private readonly FakeBoardController _board = new(State("USD", "GBP"));
    private readonly StubHistoryService _history = new();
    private readonly StubPreferences _preferences = new();
    private readonly FakeHistoryRangeService _ranges = new();
    private readonly FakeFileDialogs _files = new();
    private readonly TimerTimeProvider _clock = new(new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero));

    public void Dispose() => _culture.Dispose();

    private static BoardState State(params string[] favorites) => new(
        Eur, "1", 1, AmountDriver.Source,
        favorites.Select(f => new FavoriteQuote(StubCurrencyCatalog.Info(f, f), null, null, null, null)).ToArray(),
        null, null);

    /// <summary>
    /// One point per day from the requested date (today − 40): 1.00 up to day 10, 1.04 up to day 33, 1.0296 after,
    /// so −1.00 % over 7 days and +2.96 % over 30 days.
    /// </summary>
    private static double[] FortyOneDays() =>
        Enumerable.Range(0, 41).Select(i => i <= 10 ? 1.00 : i <= 33 ? 1.04 : 1.0296).ToArray();

    private ChartViewModel Create()
    {
        var vm = new ChartViewModel(_board, _history, _preferences, _preferences.UpdateAsync, new ImmediateDispatcher(),
            _ranges, _files, isDemo: false, _clock);
        vm.Resize(300, 140);
        return vm;
    }

    private async Task<ChartViewModel> LoadedAsync()
    {
        _history.Add("EUR", "USD", HistoryRange.Month, 1.08, 1.09);
        _history.Add("EUR", "USD", HistoryRange.Year, 1.07, 1.09);
        _ranges.Add("EUR", "USD", HistoryDetail.Full, FortyOneDays());
        var vm = Create();
        await vm.LoadAsync();
        await vm.StatisticsTask;
        await vm.ChangeWindowsTask;
        return vm;
    }

    private string WindowCall(ChartViewModel vm, string quote = "USD") =>
        $"EUR/{quote}/{vm.Today.AddDays(-(ChartChangeWindow.MonthDays + ChartViewModel.ChangeWindowMarginDays)):yyyy-MM-dd}/{vm.Today:yyyy-MM-dd}/Full";

    [Fact]
    public async Task Pills_ShowTheLatestWeekAndMonth()
    {
        using var vm = await LoadedAsync();

        Assert.Equal("1.00% 7d", vm.WeekChangeText);
        Assert.Equal(TrendDirection.Down, vm.WeekChangeDirection);
        Assert.Equal("down 1.00% over the last 7 days", vm.WeekChangeAccessibleName);
        Assert.Equal("2.96% 30d", vm.MonthChangeText);
        Assert.Equal(TrendDirection.Up, vm.MonthChangeDirection);
        Assert.Equal("up 2.96% over the last 30 days", vm.MonthChangeAccessibleName);
        Assert.Contains(WindowCall(vm), _ranges.Calls);
    }

    [Fact]
    public async Task Pills_DoNotDependOnTheRange_AndAreNotRequestedAgain()
    {
        using var vm = await LoadedAsync();

        await vm.SelectRangeCommand.ExecuteAsync(HistoryRange.Year);
        await vm.ChangeWindowsTask;

        Assert.Equal("1.00% 7d", vm.WeekChangeText);
        Assert.Equal("2.96% 30d", vm.MonthChangeText);
        Assert.Single(_ranges.Calls, c => c == WindowCall(vm));
    }

    [Fact]
    public async Task ShortSeries_ShowsNoPill()
    {
        _history.Add("EUR", "USD", HistoryRange.Month, 1.08, 1.09);
        _ranges.Add("EUR", "USD", HistoryDetail.Full, 1.0, 1.1, 1.2);
        using var vm = Create();

        await vm.LoadAsync();
        await vm.ChangeWindowsTask;

        Assert.Empty(vm.WeekChangeText);
        Assert.Empty(vm.MonthChangeText);
        Assert.Empty(vm.WeekChangeAccessibleName);
    }

    [Fact]
    public async Task PairChange_RequestsTheNewPair_NeverKeepsTheOldPills()
    {
        using var vm = await LoadedAsync();
        _history.Add("EUR", "GBP", HistoryRange.Month, 0.85, 0.86); // no complete series for EUR/GBP

        _board.Publish(State("GBP"));
        await vm.ChangeWindowsTask;

        Assert.Contains(WindowCall(vm, "GBP"), _ranges.Calls);
        Assert.Empty(vm.WeekChangeText);
        Assert.Empty(vm.MonthChangeText);
        Assert.Equal(TrendDirection.Flat, vm.WeekChangeDirection);
    }

    [Fact]
    public async Task PairChange_ShowsThePillsOfTheNewPair()
    {
        using var vm = await LoadedAsync();
        _history.Add("EUR", "GBP", HistoryRange.Month, 0.85, 0.86);
        _ranges.Add("EUR", "GBP", HistoryDetail.Full, Enumerable.Repeat(0.85, 41).ToArray());

        _board.Publish(State("GBP"));
        await vm.ChangeWindowsTask;

        Assert.Equal("0.00% 7d", vm.WeekChangeText);
        Assert.Equal(TrendDirection.Flat, vm.MonthChangeDirection);
    }

    [Fact]
    public async Task Reload_RequestsThePillsAgain()
    {
        using var vm = await LoadedAsync();

        await vm.ReloadAsync();
        await vm.ChangeWindowsTask;

        Assert.Equal(2, _ranges.Calls.Count(c => c == WindowCall(vm)));
        Assert.Equal("2.96% 30d", vm.MonthChangeText);
    }

    [Fact]
    public async Task ShortConstructor_ShowsNoPill()
    {
        _history.Add("EUR", "USD", HistoryRange.Month, 1.0, 1.2);
        using var vm = new ChartViewModel(_board, _history, _preferences, _preferences.UpdateAsync, new ImmediateDispatcher());
        vm.Resize(300, 140);

        await vm.LoadAsync();
        await vm.ChangeWindowsTask;

        Assert.Empty(vm.WeekChangeText);
        Assert.Empty(vm.MonthChangeText);
    }
}
