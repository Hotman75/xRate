using System.Globalization;
using xRate.Core.Currencies;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;
using xRate.Presentation.ViewModels;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>"Check your bank's fee" (market EUR→USD 1.0968, EUR→GBP 0.85).</summary>
public class BankMarkupViewModelTests
{
    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-US");
    private readonly FakeBoardController _board = new(BoardStates.Default());
    private readonly List<double> _applied = [];

    private static double? Market(CurrencyCode from, CurrencyCode to) => (from.Value, to.Value) switch
    {
        ("EUR", "USD") => 1.0968,
        ("EUR", "GBP") => 0.85,
        _ => null,
    };

    private BankMarkupViewModel Create() => new(_board, Market, _applied.Add, EnglishAppTexts.Instance, En);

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
}
