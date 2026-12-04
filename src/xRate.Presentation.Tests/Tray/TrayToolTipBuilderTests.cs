using System.Globalization;
using xRate.Core.Models;
using xRate.Presentation.Board;
using xRate.Presentation.Conversions;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;
using xRate.Presentation.Tray;
using static xRate.Presentation.Tests.Fakes.BoardStates;

namespace xRate.Presentation.Tests.Tray;

/// <summary>Phase 7b §2.8 : infobulle de l'icône, 127 caractères au plus.</summary>
public class TrayToolTipBuilderTests
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static readonly DateOnly Dec1 = new(2026, 12, 1);

    [Fact]
    public void Board_GivesTitleThreeRatesAndTheDate()
    {
        BoardState state = Default() with
        {
            Quotes = [Quote("USD", 110, 1.0842), Quote("GBP", 85, 0.85), Quote("JPY", null, null), Quote("CHF", 95, 0.95), Quote("CAD", 150, 1.5)],
        };

        string tip = TrayToolTipBuilder.Build(state, SyncStatus.Ok, Dec1, EnglishAppTexts.Instance, Inv);

        string date = ConversionDateFormatter.ShortDate(Dec1, Inv);
        Assert.Equal($"xRate\n1 EUR = 1.0842 USD\n1 EUR = 0.8500 GBP\n1 EUR = 0.9500 CHF\nRates from {date}", tip);
    }

    [Fact]
    public void Offline_SaysSo()
    {
        string tip = TrayToolTipBuilder.Build(Default(), SyncStatus.Offline, Dec1, EnglishAppTexts.Instance, Inv);

        Assert.EndsWith($"Offline · rates from {ConversionDateFormatter.ShortDate(Dec1, Inv)}", tip, StringComparison.Ordinal);
    }

    [Fact]
    public void DatedBoard_ShowsTheDateOfTheRates()
    {
        var march1 = new DateOnly(2024, 3, 1);
        BoardState state = Default() with { Context = BoardRateContext.None with { AsOf = march1 } };

        string tip = TrayToolTipBuilder.Build(state, SyncStatus.Ok, Dec1, EnglishAppTexts.Instance, Inv);

        Assert.EndsWith($"Rates of {ConversionDateFormatter.LongDate(march1, Inv)}", tip, StringComparison.Ordinal);
    }

    [Fact]
    public void NoRatesNoDate_IsTheTitle()
    {
        BoardState state = Default() with { Quotes = [Quote("USD", null, null)] };

        Assert.Equal("xRate", TrayToolTipBuilder.Build(state, SyncStatus.Ok, null, EnglishAppTexts.Instance, Inv));
    }

    [Fact]
    public void TooLong_DropsRateLinesFromTheLast()
    {
        string line = new('a', 40);

        string tip = TrayToolTipBuilder.Build("xRate", [line + "1", line + "2", line + "3"], "Rates from Dec 1");

        Assert.True(tip.Length <= TrayToolTipBuilder.MaxLength);
        Assert.Equal($"xRate\n{line}1\n{line}2\nRates from Dec 1", tip);
    }

    [Fact]
    public void FarTooLong_DropsEverythingButTheTitle()
    {
        string tip = TrayToolTipBuilder.Build("xRate", [new string('a', 130)], new string('b', 130));

        Assert.Equal("xRate", tip);
        Assert.Equal(TrayToolTipBuilder.MaxLength, TrayToolTipBuilder.Build(new string('x', 200), [], null).Length);
    }

    [Fact]
    public void AtMostThreeRateLines()
    {
        string tip = TrayToolTipBuilder.Build("xRate", ["1", "2", "3", "4"], null);

        Assert.Equal("xRate\n1\n2\n3", tip);
    }
}
