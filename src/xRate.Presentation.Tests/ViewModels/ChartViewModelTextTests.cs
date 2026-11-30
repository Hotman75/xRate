using System.Globalization;
using xRate.Core.Board;
using xRate.Core.Currencies;
using xRate.Core.Helpers;
using xRate.Core.History;
using xRate.Presentation.Board;
using xRate.Presentation.Formatting;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.ViewModels;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>Textes de la carte du graphe (paire, taux, pastille, axe, bulle, accessibilité), culture en-US.</summary>
public sealed class ChartViewModelTextTests : IDisposable
{
    private static readonly CurrencyCode Eur = CurrencyCode.Parse("EUR");
    private static readonly CurrencyCode Gbp = CurrencyCode.Parse("GBP");

    private readonly IDisposable _culture = UserCulture.Override(CultureInfo.GetCultureInfo("en-US"));
    private readonly FakeBoardController _board = new(State(Eur, null, ("USD", 1.1), ("GBP", 0.85)));
    private readonly StubHistoryService _history = new();
    private readonly StubPreferences _preferences = new();

    public void Dispose() => _culture.Dispose();

    private static BoardState State(CurrencyCode source, CurrencyCode? selected, params (string Code, double? Rate)[] favorites) => new(
        source, "1", 1, AmountDriver.Source,
        favorites.Select(f => new FavoriteQuote(StubCurrencyCatalog.Info(f.Code, f.Code), f.Rate, f.Rate, null, null)).ToArray(),
        selected, null);

    private ChartViewModel Create()
    {
        var vm = new ChartViewModel(_board, _history, _preferences, _preferences.UpdateAsync, new ImmediateDispatcher());
        vm.Resize(300, 140);
        return vm;
    }

    [Fact]
    public void Ctor_PairRateAndAccessibleName()
    {
        using var vm = Create();

        Assert.Equal("EUR → USD", vm.PairText);
        Assert.Equal(1.1, vm.CurrentRate);
        Assert.Equal("1.1000", vm.RateText);
        Assert.Equal("EUR to USD history chart", vm.AccessibleName);
        Assert.Equal("EUR to USD history chart, 1 month, 1.1000", vm.AccessibleSummary);
        Assert.Equal(string.Empty, vm.TrendText);
        Assert.Empty(vm.AxisLabels);
        Assert.Equal(string.Empty, vm.HoverText);
    }

    [Fact]
    public async Task LoadAsync_TrendPillAxisAndSummary()
    {
        _history.Add("EUR", "USD", HistoryRange.Month, 1.0, 1.1, 1.2);
        using var vm = Create();

        await vm.LoadAsync();

        Assert.Equal("+20.00%", vm.TrendText);
        Assert.NotEmpty(vm.AxisLabels);
        Assert.Equal("Nov 1", vm.AxisLabels[0].Text);
        Assert.Equal(vm.Layout.DateTicks[0].X, vm.AxisLabels[0].X);
        Assert.Equal("EUR to USD history chart, 1 month, 1.1000, up 20.00%", vm.AccessibleSummary);
    }

    [Fact]
    public async Task Hover_UpdatesBubbleText_ClearedOnClear()
    {
        _history.Add("EUR", "USD", HistoryRange.Month, 1.0, 1.0942, 1.2);
        using var vm = Create();
        await vm.LoadAsync();

        vm.HoverIndex(1);
        Assert.Equal("Nov 2 · 1.0942", vm.HoverText);

        vm.ClearHover();
        Assert.Equal(string.Empty, vm.HoverText);
    }

    [Fact]
    public async Task SelectRange_Year_AxisShowsMonths()
    {
        _history.Add("EUR", "USD", HistoryRange.Year, 1.0, 1.1);
        using var vm = Create();

        await vm.SelectRangeCommand.ExecuteAsync(HistoryRange.Year);

        Assert.All(vm.AxisLabels, l => Assert.Equal("Nov", l.Text));
        Assert.Contains("1 year", vm.AccessibleSummary, StringComparison.Ordinal);
    }

    [Fact]
    public async Task NoBoardRate_FallsBackToLastPoint()
    {
        _board.Publish(State(Eur, null, ("USD", null)));
        _history.Add("EUR", "USD", HistoryRange.Month, 1.0, 1.25);
        using var vm = Create();
        Assert.Equal(AmountFormatter.Unknown, vm.RateText);

        await vm.LoadAsync();

        Assert.Equal("1.2500", vm.RateText);
    }

    [Fact]
    public void BoardRateChanged_SamePair_RateTextNotified()
    {
        using var vm = Create();
        var changed = new List<string?>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        _board.Publish(State(Eur, null, ("USD", 1.2), ("GBP", 0.85)));

        Assert.Equal("1.2000", vm.RateText);
        Assert.Contains(nameof(ChartViewModel.RateText), changed);
    }

    [Fact]
    public void SelectionChanged_PairTextFollows()
    {
        using var vm = Create();

        _board.Publish(State(Eur, Gbp, ("USD", 1.1), ("GBP", 0.85)));

        Assert.Equal("EUR → GBP", vm.PairText);
        Assert.Equal("0.8500", vm.RateText);
        Assert.Equal("EUR to GBP history chart", vm.AccessibleName);
    }

    [Fact]
    public void NoFavorite_EmptyTexts()
    {
        _board.Publish(State(Eur, null));
        using var vm = Create();

        Assert.Equal(string.Empty, vm.PairText);
        Assert.Equal(AmountFormatter.Unknown, vm.RateText);
        Assert.Equal(string.Empty, vm.AccessibleName);
        Assert.Equal(string.Empty, vm.AccessibleSummary);
    }
}
