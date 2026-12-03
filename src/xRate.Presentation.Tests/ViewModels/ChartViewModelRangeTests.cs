using System.Globalization;
using xRate.Core.Board;
using xRate.Core.Currencies;
using xRate.Core.Helpers;
using xRate.Core.History;
using xRate.Presentation.Board;
using xRate.Presentation.Formatting;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;
using xRate.Presentation.ViewModels;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>Phase 7b §2.6 : plage libre, statistiques Low / High / Avg et export CSV de la carte graphe.</summary>
public sealed class ChartViewModelRangeTests : IDisposable
{
    private static readonly CurrencyCode Eur = CurrencyCode.Parse("EUR");
    private static readonly DateOnly Today = new(2026, 11, 30);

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

    private ChartViewModel Create(bool isDemo = false)
    {
        var vm = new ChartViewModel(_board, _history, _preferences, _preferences.UpdateAsync, new ImmediateDispatcher(),
            _ranges, _files, isDemo, _clock);
        vm.Resize(300, 140);
        return vm;
    }

    private async Task<ChartViewModel> LoadedAsync(bool isDemo = false)
    {
        _history.Add("EUR", "USD", HistoryRange.Month, 1.08, 1.09);
        _ranges.Add("EUR", "USD", HistoryDetail.Full, 1.0820, 1.0712, 1.0931, 1.0817);
        var vm = Create(isDemo);
        await vm.LoadAsync();
        await vm.StatisticsTask;
        return vm;
    }

    [Fact]
    public void Ctor_FlyoutDatesFollowTheRange()
    {
        using var vm = Create();

        Assert.True(vm.IsCustomRangeAvailable);
        Assert.False(vm.IsCustomRange);
        Assert.Equal(new DateOnly(2026, 10, 30), vm.CustomFrom);
        Assert.Equal(Today, vm.CustomTo);
        Assert.Equal(Today, vm.Today);
        Assert.True(vm.CanApplyCustomRange);
        Assert.Empty(vm.CustomRangeError);
        Assert.Equal("Custom", vm.CustomRangeText);
        Assert.Equal("Apply", vm.ApplyText);
    }

    [Fact]
    public void OldConstructor_HasNoCustomRangeNorExport()
    {
        using var vm = new ChartViewModel(_board, _history, _preferences, _preferences.UpdateAsync, new ImmediateDispatcher());

        Assert.False(vm.IsCustomRangeAvailable);
        Assert.False(vm.IsExportAvailable);
        Assert.False(vm.CanApplyCustomRange);
    }

    [Theory]
    [InlineData("2026-11-01", "2026-12-01", "Date is in the future")]
    [InlineData("1998-12-31", "2000-01-01", "No rates before Jan 4, 1999")]
    [InlineData("2026-11-10", "2026-11-10", "Invalid date")]
    [InlineData("2026-11-20", "2026-11-10", "Invalid date")]
    public void ValidateRange_RejectsBadRanges(string from, string to, string expected)
    {
        string? error = ChartViewModel.ValidateRange(DateOnly.Parse(from, CultureInfo.InvariantCulture),
            DateOnly.Parse(to, CultureInfo.InvariantCulture), Today, EnglishAppTexts.Instance);

        Assert.Equal(expected, error);
    }

    [Fact]
    public void ValidateRange_AcceptsFirstEcbDayAndToday()
    {
        Assert.Null(ChartViewModel.ValidateRange(new DateOnly(1999, 1, 4), Today, Today, EnglishAppTexts.Instance));
    }

    [Fact]
    public void InvalidDates_ShowTheErrorAndDisableApply()
    {
        using var vm = Create();

        vm.CustomTo = Today.AddDays(1);

        Assert.Equal("Date is in the future", vm.CustomRangeError);
        Assert.False(vm.CanApplyCustomRange);
        Assert.False(vm.ApplyCustomRangeCommand.CanExecute(null));

        vm.CustomTo = null;
        Assert.Empty(vm.CustomRangeError);
        Assert.False(vm.CanApplyCustomRange);
    }

    [Fact]
    public async Task ApplyCustomRange_LoadsTheRangeWithoutSavingIt()
    {
        _ranges.Add("EUR", "USD", HistoryDetail.Chart, 1.1, 1.2, 1.3);
        _ranges.Add("EUR", "USD", HistoryDetail.Full, 1.1, 1.2, 1.3);
        using var vm = Create();
        await vm.LoadAsync();
        vm.CustomFrom = new DateOnly(2024, 1, 1);
        vm.CustomTo = new DateOnly(2024, 3, 1);

        await vm.ApplyCustomRangeCommand.ExecuteAsync(null);
        await vm.StatisticsTask;

        Assert.True(vm.IsCustomRange);
        Assert.Equal(new DateOnly(2024, 1, 1), vm.AppliedFrom);
        Assert.Equal(new DateOnly(2024, 3, 1), vm.AppliedTo);
        Assert.Contains("EUR/USD/2024-01-01/2024-03-01/Chart", _ranges.Calls);
        Assert.Equal(3, vm.Layout.Samples.Count);
        Assert.Equal(HistoryRange.Month, vm.Range);
        Assert.Equal(HistoryRange.Month, _preferences.Current.ChartRange);
    }

    [Fact]
    public async Task SelectRange_LeavesTheCustomRange_EvenForTheSameRange()
    {
        _history.Add("EUR", "USD", HistoryRange.Month, 1.0, 1.1);
        _ranges.Add("EUR", "USD", HistoryDetail.Chart, 1.1, 1.2, 1.3);
        using var vm = Create();
        await vm.LoadAsync();
        await vm.ApplyCustomRangeCommand.ExecuteAsync(null);
        Assert.True(vm.IsCustomRange);

        await vm.SelectRangeCommand.ExecuteAsync(HistoryRange.Month);

        Assert.False(vm.IsCustomRange);
        Assert.Null(vm.AppliedFrom);
        Assert.Equal(2, vm.Layout.Samples.Count);
    }

    [Theory]
    [InlineData(7, HistoryRange.Week)]
    [InlineData(31, HistoryRange.Month)]
    [InlineData(90, HistoryRange.ThreeMonths)]
    [InlineData(124, HistoryRange.ThreeMonths)]
    [InlineData(365, HistoryRange.Year)]
    [InlineData(2000, HistoryRange.FiveYears)]
    public void TextRangeFor_PicksTheClosestPreset(int days, HistoryRange expected)
    {
        var from = new DateOnly(2020, 1, 1);
        Assert.Equal(expected, ChartViewModel.TextRangeFor(from, from.AddDays(days)));
    }

    [Fact]
    public async Task Statistics_UseTheCompleteSeries()
    {
        using var vm = await LoadedAsync();

        Assert.True(vm.HasStatistics);
        Assert.Equal(1.0712, vm.Statistics!.Min.Rate);
        Assert.Equal(1.0931, vm.Statistics.Max.Rate);
        Assert.StartsWith("Low 1.0712 · ", vm.LowText, StringComparison.Ordinal);
        Assert.StartsWith("High 1.0931 · ", vm.HighText, StringComparison.Ordinal);
        Assert.Equal("Avg 1.082", vm.AverageText[..9]);
        Assert.Equal("Low 1.0712", vm.LowValueText);
        Assert.Equal("High 1.0931", vm.HighValueText);
        Assert.NotEmpty(vm.LowDateText);
        Assert.EndsWith(vm.HighDateText, vm.HighText, StringComparison.Ordinal);
        Assert.Equal($"{vm.LowValueText} · {vm.LowDateText}", vm.LowText);
        Assert.DoesNotContain('⁠', vm.LowText);
        Assert.DoesNotContain('⁠', vm.HighText);
        Assert.Contains("EUR/USD/2026-10-30/2026-11-30/Full", _ranges.Calls);
    }

    [Fact]
    public async Task Statistics_WithoutRangeService_UseTheSeriesShown()
    {
        _history.Add("EUR", "USD", HistoryRange.Month, 1.0, 1.2);
        using var vm = new ChartViewModel(_board, _history, _preferences, _preferences.UpdateAsync, new ImmediateDispatcher());
        vm.Resize(300, 140);

        await vm.LoadAsync();

        Assert.Equal(1.0, vm.Statistics!.Min.Rate);
        Assert.Equal(1.2, vm.Statistics.Max.Rate);
    }

    [Fact]
    public async Task Statistics_ClearedWhenThePairChanges()
    {
        using var vm = await LoadedAsync();

        _board.Publish(State("GBP"));

        Assert.False(vm.HasStatistics);
        Assert.Empty(vm.LowText);
        Assert.Empty(vm.LowValueText);
        Assert.Empty(vm.LowDateText);
        Assert.Empty(vm.HighValueText);
        Assert.Empty(vm.HighDateText);
    }

    [Fact]
    public async Task ExportCsv_SavesTheCompleteSeries_AndShowsSaved()
    {
        using var vm = await LoadedAsync();
        Assert.True(vm.ExportCsvCommand.CanExecute(null));

        await vm.ExportCsvCommand.ExecuteAsync(null);

        var (name, ext, content) = Assert.Single(_files.Saved);
        Assert.Equal("xRate_EUR-USD_2026-10-30_2026-11-30.csv", name);
        Assert.Equal(".csv", ext);
        Assert.Equal(5, content.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
        Assert.True(vm.IsSavedVisible);
        Assert.Equal("Saved", vm.SavedText);

        _clock.Advance(TimeSpan.FromSeconds(2));
        Assert.False(vm.IsSavedVisible);
    }

    [Fact]
    public async Task ExportCsv_Cancelled_ShowsNothing()
    {
        using var vm = await LoadedAsync();
        _files.SaveResult = false;

        await vm.ExportCsvCommand.ExecuteAsync(null);

        Assert.False(vm.IsSavedVisible);
        Assert.False(vm.IsExporting);
    }

    [Fact]
    public async Task ExportCsv_HiddenInDemoMode()
    {
        using var vm = await LoadedAsync(isDemo: true);

        Assert.False(vm.IsExportAvailable);
        Assert.False(vm.ExportCsvCommand.CanExecute(null));
    }

    [Fact]
    public void ExportCsv_DisabledWithoutData()
    {
        using var vm = Create();

        Assert.True(vm.IsExportAvailable);
        Assert.False(vm.ExportCsvCommand.CanExecute(null));
    }
}
