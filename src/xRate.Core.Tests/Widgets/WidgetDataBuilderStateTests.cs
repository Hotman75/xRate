using xRate.Core.Text;
using xRate.Core.Widgets;
using static xRate.Core.Tests.Widgets.WidgetTestData;

namespace xRate.Core.Tests.Widgets;

/// <summary>"Swap" and "Next" buttons of the small card (<see cref="WidgetCardInput.State"/>).</summary>
public class WidgetDataBuilderStateTests
{
    private static WidgetCardData Build(WidgetCardInput input) =>
        WidgetDataBuilder.Build(input, French, EnglishSyncTexts.Instance, TimeZoneInfo.Utc);

    [Fact]
    public void Small_Default_SameRowAsBefore_WithButtons()
    {
        var data = Build(Input(WidgetSize.Small, [Usd, Gbp]));

        var row = Assert.Single(data.Rows);
        Assert.Equal("USD", row.Code);
        Assert.Equal("EURUSD", row.Pair);
        Assert.Equal(("EUR", "USD"), (row.OpenBase, row.OpenQuote));
        Assert.Equal("1 EUR → USD", data.PairLabel);
        Assert.True(data.CanSwap);
        Assert.True(data.HasNext);
        Assert.Equal("pair=0;inverted=1", data.SwapState);
        Assert.Equal("pair=1;inverted=0", data.NextState);
        Assert.Equal("Swap", data.SwapText);
        Assert.Equal("Next favorite", data.NextText);
    }

    [Fact]
    public void Small_Inverted_ShowsInverseValueAndLabel()
    {
        var inverted = Build(Input(WidgetSize.Small, [Usd]) with { State = new WidgetViewState(0, true) });
        var expected = Build(Input(WidgetSize.Small, [Quote("USD", "US dollar", 1 / 1.0969, null)]));

        var row = Assert.Single(inverted.Rows);
        Assert.Equal(expected.Rows[0].Value, row.Value);
        Assert.Equal("1 USD → EUR", inverted.PairLabel);
        // The open action opens the pair as shown: favorite → source.
        Assert.Equal("USDEUR", row.Pair);
        Assert.Equal(("USD", "EUR"), (row.OpenBase, row.OpenQuote));
        Assert.Equal("pair=0;inverted=0", inverted.SwapState);
        Assert.Equal("USD EUR 7 days", row.SparkAlt);
    }

    [Fact]
    public void Small_Inverted_ChangeOfTheInverseRate()
    {
        var data = Build(Input(WidgetSize.Small, [Gbp]) with { State = new WidgetViewState(0, true) });

        // GBP −1.2 % → the inverse rose: 100 / 98.8 − 1 ≈ +1.21 %.
        var row = Assert.Single(data.Rows);
        Assert.Equal("up", row.Trend);
    }

    [Theory]
    [InlineData(WidgetSize.Small, 1.0969, true)]
    [InlineData(WidgetSize.Small, 20345.0, true)]
    [InlineData(WidgetSize.Small, 0.00005882, false)]
    [InlineData(WidgetSize.Small, 1234567890.0, false)]
    [InlineData(WidgetSize.Medium, 0.00005882, true)]
    public void LongValue_HidesSparklineOnSmallCardOnly(WidgetSize size, double rate, bool hasSparkline)
    {
        var data = Build(Input(size, [Quote("USD", "US dollar", rate, 0.4, rate * 0.9, rate)]));

        var row = Assert.Single(data.Rows);
        Assert.Equal(hasSparkline, row.Spark.Length > 0);
        Assert.NotEmpty(row.ChangeText);
    }

    [Fact]
    public void Small_OneFavorite_SwapButNoNext()
    {
        var data = Build(Input(WidgetSize.Small, [Usd]) with { FavoriteCount = 1 });

        Assert.True(data.CanSwap);
        Assert.False(data.HasNext);
    }

    [Fact]
    public void Small_FavoriteCount_DrivesNextState()
    {
        var data = Build(Input(WidgetSize.Small, [Gbp]) with { FavoriteCount = 3, State = new WidgetViewState(2, false) });

        Assert.True(data.HasNext);
        Assert.Equal("pair=0;inverted=0", data.NextState);
    }

    [Fact]
    public void Small_NoFavorite_NoButtons()
    {
        var data = Build(Input(WidgetSize.Small, []));

        Assert.False(data.CanSwap);
        Assert.False(data.HasNext);
        Assert.Equal(string.Empty, data.PairLabel);
    }

    [Theory]
    [InlineData(WidgetSize.Medium)]
    [InlineData(WidgetSize.Large)]
    public void MediumAndLarge_IgnoreState_NoButtons(WidgetSize size)
    {
        var normal = Build(Input(size));
        var withState = Build(Input(size) with { State = new WidgetViewState(1, true) });

        Assert.Equal(normal.Rows, withState.Rows);
        Assert.False(withState.CanSwap);
        Assert.False(withState.HasNext);
        Assert.Equal(string.Empty, withState.SwapState);
        Assert.Equal(string.Empty, withState.NextState);
    }

    [Fact]
    public void Json_CarriesButtonFields()
    {
        string json = WidgetDataBuilder.ToJson(Build(Input(WidgetSize.Small, [Usd, Gbp]) with { SwapText = "Inverser" }));

        Assert.Contains("\"canSwap\":true", json);
        Assert.Contains("\"hasNext\":true", json);
        Assert.Contains("\"swapState\":\"pair=0;inverted=1\"", json);
        Assert.Contains("\"swapText\":\"Inverser\"", json);
    }

    [Theory]
    [InlineData(-1.2, 1.2146)]
    [InlineData(0.0, 0.0)]
    [InlineData(25.0, -20.0)]
    public void InverseChange_Values(double percent, double expected)
    {
        Assert.Equal(expected, WidgetQuoteInverter.InverseChange(percent)!.Value, 3);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(-100.0)]
    [InlineData(double.NaN)]
    public void InverseChange_Unknown(double? percent)
    {
        Assert.Null(WidgetQuoteInverter.InverseChange(percent));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0.0)]
    [InlineData(-2.0)]
    [InlineData(double.PositiveInfinity)]
    public void Inverse_Unknown(double? value)
    {
        Assert.Null(WidgetQuoteInverter.Inverse(value));
    }

    [Fact]
    public void Invert_SwapsSeriesCurrencies()
    {
        var inverted = WidgetQuoteInverter.Invert(Usd);

        Assert.Equal(Usd.Sparkline!.Quote, inverted.Sparkline!.Base);
        Assert.Equal(Usd.Sparkline.Base, inverted.Sparkline.Quote);
        Assert.Equal(1 / 1.09, inverted.Sparkline.Points[0].Rate, 10);
        Assert.Equal(1 / 1.0969, inverted.Rate!.Value, 10);
    }
}
