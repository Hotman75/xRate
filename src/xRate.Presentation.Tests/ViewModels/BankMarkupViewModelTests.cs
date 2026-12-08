using System.Globalization;
using xRate.Core.Currencies;
using xRate.Core.Settings;
using xRate.Presentation.Board;
using xRate.Presentation.Tests.Board;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;
using xRate.Presentation.ViewModels;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>"Check your bank's fee" (undated market EUR→USD 1.0968, EUR→GBP 0.85, plus dated board modes).</summary>
public class BankMarkupViewModelTests
{
    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-US");
    private static readonly DateOnly March1 = new(2024, 3, 1);
    private static readonly DateOnly Feb1 = new(2024, 2, 1);
    private readonly FakeBoardController _board = new(BoardStates.Default());
    private readonly List<double> _applied = [];

    private static double? Market(CurrencyCode from, CurrencyCode to) => (from.Value, to.Value) switch
    {
        ("EUR", "USD") => 1.0968,
        ("EUR", "GBP") => 0.85,
        _ => null,
    };

    private static BoardState DatedBoard(
        DateOnly asOf,
        double? usd,
        double? gbp,
        double? jpy = null,
        bool isLoadingDated = false,
        double? feePercent = null) =>
        BoardStates.Default() with
        {
            Quotes =
            [
                BoardStates.Quote("USD", usd is { } u ? 100 * u : null, usd),
                BoardStates.Quote("GBP", gbp is { } g ? 100 * g : null, gbp),
                BoardStates.Quote("JPY", jpy is { } j ? 100 * j : null, jpy),
            ],
            Context = new BoardRateContext(feePercent, asOf, null, isLoadingDated, null),
        };

    private BankMarkupViewModel Create(FakeHistoricalRates? historical = null) =>
        new(_board, Market, _applied.Add, EnglishAppTexts.Instance, En, historical);

    [Fact]
    public void Defaults_BoardSourceAndFirstQuote_Hint()
    {
        using var vm = Create();

        Assert.Equal(["EUR", "USD", "GBP", "JPY"], vm.Currencies);
        Assert.Equal("EUR", vm.PaidCurrency);
        Assert.Equal("USD", vm.ReceivedCurrency);
        Assert.False(vm.HasResult);
        Assert.False(vm.CanApply);
        Assert.False(vm.ApplyCommand.CanExecute(null));
        Assert.Equal(EnglishAppTexts.Instance.BankCheckHint, vm.StatusText);
        Assert.Equal("Check your bank's fee", vm.HeaderText);
        Assert.Equal("Use as my fee", vm.ApplyText);
    }

    [Fact]
    public void Defaults_SelectedQuoteIsReceived()
    {
        _board.Publish(BoardStates.Default(selected: "GBP"));

        using var vm = Create();

        Assert.Equal("GBP", vm.ReceivedCurrency);
    }

    [Fact]
    public void Amounts_ComputeLive()
    {
        using var vm = Create();

        vm.PaidAmount = 112;
        Assert.False(vm.HasResult);
        vm.ReceivedAmount = 120;

        Assert.True(vm.HasResult);
        Assert.Equal("Bank rate 1 EUR = 1.0714 USD · 2.3% below market", vm.ResultText);
        Assert.Equal("Market 1.0968 · costs you 2.59 EUR", vm.DetailText);
        Assert.Equal(string.Empty, vm.StatusText);
        Assert.True(vm.CanApply);
        Assert.True(vm.ApplyCommand.CanExecute(null));
    }

    [Fact]
    public void Apply_SetsTheRoundedMarkup()
    {
        using var vm = Create();
        vm.PaidAmount = 112;
        vm.ReceivedAmount = 120;

        vm.ApplyCommand.Execute(null);

        Assert.Equal([2.3], _applied);
    }

    [Fact]
    public void BetterThanMarket_CannotApply()
    {
        using var vm = Create();
        vm.PaidAmount = 100;
        vm.ReceivedAmount = 110;

        Assert.Equal("Bank rate 1 EUR = 1.1000 USD · 0.3% above market", vm.ResultText);
        Assert.Equal("Market 1.0968 · saves you 0.29 EUR", vm.DetailText);
        Assert.False(vm.CanApply);
    }

    [Fact]
    public void NoMarketRate_SaysSo()
    {
        using var vm = Create();
        vm.PaidAmount = 100;
        vm.ReceivedAmount = 15000;

        vm.ReceivedCurrency = "JPY";

        Assert.False(vm.HasResult);
        Assert.Equal("No market rate for this pair yet.", vm.StatusText);
        Assert.Equal(string.Empty, vm.ResultText);
    }

    [Fact]
    public void SameCurrency_Hint()
    {
        using var vm = Create();
        vm.PaidAmount = 100;
        vm.ReceivedAmount = 100;

        vm.ReceivedCurrency = "EUR";

        Assert.False(vm.HasResult);
        Assert.Equal(EnglishAppTexts.Instance.BankCheckHint, vm.StatusText);
    }

    [Fact]
    public void Board_CurrencyRemoved_Replaced_OthersKept()
    {
        using var vm = Create();
        vm.ReceivedCurrency = "GBP";

        _board.Publish(BoardStates.Default() with { Quotes = [BoardStates.Quote("USD", 110, 1.1)] });

        Assert.Equal(["EUR", "USD"], vm.Currencies);
        Assert.Equal("EUR", vm.PaidCurrency);
        Assert.Equal("USD", vm.ReceivedCurrency);
    }

    [Fact]
    public void Dispose_StopsFollowingTheBoard()
    {
        var vm = Create();
        vm.Dispose();

        _board.Publish(BoardStates.Default() with { Quotes = [] });

        Assert.Equal(4, vm.Currencies.Count);
    }

    [Fact]
    public void Typing_ReadsTheMarketRateOncePerPair()
    {
        int reads = 0;
        double? Counting(CurrencyCode from, CurrencyCode to)
        {
            reads++;
            return Market(from, to);
        }
        using var vm = new BankMarkupViewModel(_board, Counting, _applied.Add, EnglishAppTexts.Instance, En);

        vm.PaidAmount = 1;
        vm.PaidAmount = 11;
        vm.PaidAmount = 112;
        vm.ReceivedAmount = 1;
        vm.ReceivedAmount = 12;
        vm.ReceivedAmount = 120;

        Assert.Equal(1, reads);
        Assert.Equal("Bank rate 1 EUR = 1.0714 USD · 2.3% below market", vm.ResultText);

        vm.ReceivedCurrency = "GBP";
        vm.ReceivedAmount = 95;
        Assert.Equal(2, reads);
    }

    [Fact]
    public void BoardStateChanged_ReadsTheRefreshedRate()
    {
        double usd = 1.0968;
        double? Live(CurrencyCode from, CurrencyCode to) => (from.Value, to.Value) == ("EUR", "USD") ? usd : Market(from, to);
        using var vm = new BankMarkupViewModel(_board, Live, _applied.Add, EnglishAppTexts.Instance, En);
        vm.PaidAmount = 112;
        vm.ReceivedAmount = 120;

        usd = 1.0714;
        vm.ReceivedAmount = 120.0001;
        Assert.Contains("below market", vm.ResultText, StringComparison.Ordinal);

        _board.Publish(BoardStates.Default());

        Assert.Equal(EnglishAppTexts.Instance.BankCheckAtMarket, vm.ResultText.Split(" · ")[1]);
    }

    [Fact]
    public void Dated_Direct_UsesBoardDatedMarketRate()
    {
        int latestReads = 0;
        double? CountingLatest(CurrencyCode from, CurrencyCode to)
        {
            latestReads++;
            return Market(from, to);
        }
        _board.Publish(DatedBoard(March1, usd: 1.08, gbp: 0.86));
        using var vm = new BankMarkupViewModel(_board, CountingLatest, _applied.Add, EnglishAppTexts.Instance, En);

        vm.PaidAmount = 100;
        vm.ReceivedAmount = 105;

        Assert.True(vm.HasResult);
        Assert.Equal(1.08, vm.Result!.MarketRate, 1e-9);
        Assert.Equal("Bank rate 1 EUR = 1.0500 USD · 2.8% below market", vm.ResultText);
        Assert.Equal("Market 1.0800 · costs you 2.78 EUR", vm.DetailText);
        Assert.Equal(string.Empty, vm.StatusText);
        Assert.Equal(0, latestReads);
    }

    [Fact]
    public void Dated_Inverse_DerivesFromBoardSourceQuote()
    {
        _board.Publish(DatedBoard(March1, usd: 1.25, gbp: 0.875));
        using var vm = Create();

        vm.PaidCurrency = "USD";
        vm.ReceivedCurrency = "EUR";
        vm.PaidAmount = 100;
        vm.ReceivedAmount = 78;

        Assert.True(vm.HasResult);
        Assert.Equal(0.8, vm.Result!.MarketRate, 1e-9);
        Assert.Equal("Bank rate 1 USD = 0.7800 EUR · 2.5% below market", vm.ResultText);
        Assert.Equal("Market 0.8000 · costs you 2.50 USD", vm.DetailText);
    }

    [Fact]
    public void Dated_Cross_DerivesFromBoardSourceQuotes()
    {
        _board.Publish(DatedBoard(March1, usd: 1.25, gbp: 0.875));
        using var vm = Create();

        vm.PaidCurrency = "USD";
        vm.ReceivedCurrency = "GBP";
        vm.PaidAmount = 100;
        vm.ReceivedAmount = 68.6;

        Assert.True(vm.HasResult);
        Assert.Equal(0.7, vm.Result!.MarketRate, 1e-9);
        Assert.Equal("Bank rate 1 USD = 0.6860 GBP · 2.0% below market", vm.ResultText);
        Assert.Equal("Market 0.7000 · costs you 2.00 USD", vm.DetailText);
    }

    [Fact]
    public void Dated_FallsBackToHistoricalCache_WithoutNetwork()
    {
        var historical = new FakeHistoricalRates
        {
            Cached = { [FakeHistoricalRates.Key("EUR", "JPY", March1)] = 160 },
        };
        _board.Publish(DatedBoard(March1, usd: 1.25, gbp: 0.875, jpy: null));
        using var vm = Create(historical);

        vm.PaidCurrency = "EUR";
        vm.ReceivedCurrency = "JPY";
        vm.PaidAmount = 100;
        vm.ReceivedAmount = 15680;

        Assert.True(vm.HasResult);
        Assert.Equal(160, vm.Result!.MarketRate, 1e-9);
        Assert.Empty(historical.Requests);

        // Inverse pair derived from the cached entry when the board does not carry the quote.
        vm.PaidCurrency = "JPY";
        vm.ReceivedCurrency = "EUR";
        vm.PaidAmount = 16000;
        vm.ReceivedAmount = 98;

        Assert.True(vm.HasResult);
        Assert.Equal(1.0 / 160, vm.Result!.MarketRate, 1e-9);
        Assert.Empty(historical.Requests);
    }

    [Fact]
    public void Dated_WhileLoading_ShowsNoRate_ThenResultWhenLoaded()
    {
        using var ctx = new BoardTestContext();
        ctx.Historical.Rates[FakeHistoricalRates.Key("EUR", "USD", March1)] = 1.08;
        ctx.Historical.Rates[FakeHistoricalRates.Key("EUR", "GBP", March1)] = 0.86;
        ctx.Historical.Rates[FakeHistoricalRates.Key("EUR", "JPY", March1)] = 162;
        ctx.Historical.Rates[FakeHistoricalRates.Key("EUR", "CHF", March1)] = 0.95;
        ctx.Historical.Hold = true;
        using var board = ctx.CreateDated();
        using var vm = new BankMarkupViewModel(board, Market, _applied.Add, EnglishAppTexts.Instance, En, ctx.Historical);
        vm.PaidAmount = 100;
        vm.ReceivedAmount = 105;
        Assert.True(vm.HasResult);
        Assert.Equal(1.0968, vm.Result!.MarketRate, 1e-9);

        board.SetAsOf(March1);

        Assert.True(board.State.Context.IsLoadingDated);
        Assert.False(vm.HasResult);
        Assert.Equal(EnglishAppTexts.Instance.BankCheckNoRate, vm.StatusText);
        Assert.Equal(string.Empty, vm.ResultText);
        Assert.Equal(string.Empty, vm.DetailText);

        ctx.Historical.ReleaseAll();

        Assert.False(board.State.Context.IsLoadingDated);
        Assert.True(vm.HasResult);
        Assert.Equal(1.08, vm.Result!.MarketRate, 1e-9);
        Assert.Equal(string.Empty, vm.StatusText);
    }

    [Fact]
    public void Dated_LoadingFlag_BlocksResultEvenIfQuotesArePopulated()
    {
        _board.Publish(BoardStates.Default() with { Context = new BoardRateContext(null, March1, null, IsLoadingDated: true, null) });
        using var vm = Create();

        vm.PaidAmount = 100;
        vm.ReceivedAmount = 105;

        Assert.False(vm.HasResult);
        Assert.Equal(EnglishAppTexts.Instance.BankCheckNoRate, vm.StatusText);
    }

    [Fact]
    public void Dated_MissingRate_ShowsNoRate_NeverFallsBackToLatest()
    {
        int latestReads = 0;
        double? LatestWithJpy(CurrencyCode from, CurrencyCode to)
        {
            latestReads++;
            return (from.Value, to.Value) == ("EUR", "JPY") ? 165 : Market(from, to);
        }
        _board.Publish(DatedBoard(March1, usd: 1.08, gbp: 0.86, jpy: null));
        using var vm = new BankMarkupViewModel(_board, LatestWithJpy, _applied.Add, EnglishAppTexts.Instance, En);

        vm.PaidCurrency = "EUR";
        vm.ReceivedCurrency = "JPY";
        vm.PaidAmount = 100;
        vm.ReceivedAmount = 16000;

        Assert.False(vm.HasResult);
        Assert.Equal(EnglishAppTexts.Instance.BankCheckNoRate, vm.StatusText);
        Assert.Equal(string.Empty, vm.ResultText);
        Assert.Equal(string.Empty, vm.DetailText);
        Assert.Equal(0, latestReads);

        // Cross pair with one missing dated leg also has no rate.
        vm.PaidCurrency = "USD";
        vm.ReceivedCurrency = "JPY";

        Assert.False(vm.HasResult);
        Assert.Equal(EnglishAppTexts.Instance.BankCheckNoRate, vm.StatusText);
        Assert.Equal(0, latestReads);
    }

    [Fact]
    public void Dated_DateChangedAndCleared_RecomputesAndReturnsToLatestRate()
    {
        int latestReads = 0;
        double? CountingLatest(CurrencyCode from, CurrencyCode to)
        {
            latestReads++;
            return Market(from, to);
        }
        using var vm = new BankMarkupViewModel(_board, CountingLatest, _applied.Add, EnglishAppTexts.Instance, En);
        vm.PaidAmount = 100;
        vm.ReceivedAmount = 105;
        Assert.Equal(1.0968, vm.Result!.MarketRate, 1e-9);
        Assert.Equal(1, latestReads);

        _board.Publish(DatedBoard(March1, usd: 1.08, gbp: 0.86));
        Assert.Equal(1.08, vm.Result!.MarketRate, 1e-9);
        Assert.Equal(1, latestReads);

        // Switching to another past date refreshes the cached entry for the same pair.
        _board.Publish(DatedBoard(Feb1, usd: 1.05, gbp: 0.84));
        Assert.Equal(1.05, vm.Result!.MarketRate, 1e-9);
        Assert.Equal(EnglishAppTexts.Instance.BankCheckAtMarket, vm.ResultText.Split(" · ")[1]);
        Assert.Equal(1, latestReads);

        // Clearing the date returns to the latest cached rate.
        _board.Publish(BoardStates.Default());
        Assert.Equal(1.0968, vm.Result!.MarketRate, 1e-9);
        Assert.Equal(2, latestReads);
    }

    [Fact]
    public void Dated_FeeActive_UsesRawDatedMarketRate()
    {
        var prefs = BoardTestContext.DefaultPreferences();
        prefs.Fees = new FeePreferences { Enabled = true, Percent = 2.5, Preset = FeePreset.Bank };
        using var ctx = new BoardTestContext(prefs);
        ctx.Historical.Rates[FakeHistoricalRates.Key("EUR", "USD", March1)] = 1.25;
        ctx.Historical.Rates[FakeHistoricalRates.Key("EUR", "GBP", March1)] = 0.875;
        ctx.Historical.Rates[FakeHistoricalRates.Key("EUR", "JPY", March1)] = 162;
        ctx.Historical.Rates[FakeHistoricalRates.Key("EUR", "CHF", March1)] = 0.95;
        using var board = ctx.CreateDated();
        board.SetAsOf(March1);

        // Sanity check: the board row carries the fee-adjusted rate in Rate and the raw dated rate in MarketRate.
        var usdQuote = board.State.Quotes.Single(q => q.Currency.Code == BoardTestContext.Usd);
        Assert.Equal(2.5, board.State.Context.FeePercent);
        Assert.Equal(1.25 * 0.975, usdQuote.Rate!.Value, 1e-9);
        Assert.Equal(1.25, usdQuote.MarketRate!.Value, 1e-9);

        using var vm = new BankMarkupViewModel(board, Market, _applied.Add, EnglishAppTexts.Instance, En, ctx.Historical);
        vm.PaidAmount = 100;
        vm.ReceivedAmount = 120;

        // Direct: compares with raw 1.25, not fee-adjusted 1.21875.
        Assert.True(vm.HasResult);
        Assert.Equal(1.25, vm.Result!.MarketRate, 1e-9);

        // Inverse: compares with raw 1 / 1.25 = 0.8.
        vm.PaidCurrency = "USD";
        vm.ReceivedCurrency = "EUR";
        vm.ReceivedAmount = 78;
        Assert.True(vm.HasResult);
        Assert.Equal(0.8, vm.Result!.MarketRate, 1e-9);

        // Cross: compares with raw 0.875 / 1.25 = 0.7.
        vm.ReceivedCurrency = "GBP";
        vm.ReceivedAmount = 68.6;
        Assert.True(vm.HasResult);
        Assert.Equal(0.7, vm.Result!.MarketRate, 1e-9);
    }
}
