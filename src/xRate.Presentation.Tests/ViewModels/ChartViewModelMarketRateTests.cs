using System.Globalization;
using xRate.Core.Board;
using xRate.Core.Currencies;
using xRate.Core.Helpers;
using xRate.Presentation.Board;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.ViewModels;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>Revue phase 7b : l'en-tête du graphe affiche le taux de marché, jamais le taux ajusté par les frais.</summary>
public sealed class ChartViewModelMarketRateTests : IDisposable
{
    private static readonly CurrencyCode Eur = CurrencyCode.Parse("EUR");

    private readonly IDisposable _culture = UserCulture.Override(CultureInfo.GetCultureInfo("en-US"));
    private readonly StubHistoryService _history = new();
    private readonly StubPreferences _preferences = new();

    public void Dispose() => _culture.Dispose();

    private static BoardState State(double? rate, double? marketRate) => new(
        Eur, "1", 1, AmountDriver.Source,
        [new FavoriteQuote(StubCurrencyCatalog.Info("USD", "USD"), rate, rate, null, null) { MarketRate = marketRate }],
        null, null);

    [Fact]
    public void Header_ShowsTheMarketRate_NotTheAdjustedRate()
    {
        var board = new FakeBoardController(State(rate: 1.0695, marketRate: 1.0969));
        using var vm = new ChartViewModel(board, _history, _preferences, _preferences.UpdateAsync, new ImmediateDispatcher());

        Assert.Equal(1.0969, vm.CurrentRate!.Value, 9);
        Assert.Contains("1.0969", vm.RateText, StringComparison.Ordinal);
    }

    [Fact]
    public void Header_FollowsTheMarketRate_WhenTheBoardChanges()
    {
        var board = new FakeBoardController(State(rate: 1.0969, marketRate: 1.0969));
        using var vm = new ChartViewModel(board, _history, _preferences, _preferences.UpdateAsync, new ImmediateDispatcher());

        board.Publish(State(rate: 1.0695, marketRate: 1.0969));

        Assert.Equal(1.0969, vm.CurrentRate!.Value, 9);
    }
}
