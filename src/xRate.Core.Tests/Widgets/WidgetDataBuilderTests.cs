using xRate.Core.Board;
using xRate.Core.Tests.Text;
using xRate.Core.Text;
using xRate.Core.Widgets;
using static xRate.Core.Tests.Widgets.WidgetTestData;

namespace xRate.Core.Tests.Widgets;

public class WidgetDataBuilderTests
{
    private static WidgetCardData Build(WidgetCardInput input, ISyncTexts? texts = null) =>
        WidgetDataBuilder.Build(input, French, texts ?? EnglishSyncTexts.Instance, TimeZoneInfo.Utc);

    [Theory]
    [InlineData(WidgetSize.Small, 1, "small")]
    [InlineData(WidgetSize.Medium, 3, "medium")]
    [InlineData(WidgetSize.Large, 5, "large")]
    public void MaxRowsAndHostName(WidgetSize size, int rows, string host)
    {
        Assert.Equal(rows, WidgetDataBuilder.MaxRows(size));
        Assert.Equal(host, WidgetDataBuilder.HostName(size));
    }

    [Fact]
    public void MaxRowsAndHostName_UnknownSize_Throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => WidgetDataBuilder.MaxRows((WidgetSize)9));
        Assert.Throws<ArgumentOutOfRangeException>(() => WidgetDataBuilder.HostName((WidgetSize)9));
    }

    [Theory]
    [InlineData(WidgetSize.Small, new[] { "USD" })]
    [InlineData(WidgetSize.Medium, new[] { "USD", "GBP", "JPY" })]
    [InlineData(WidgetSize.Large, new[] { "USD", "GBP", "JPY", "CHF", "IRR" })]
    public void Build_KeepsFirstFavoritesFittingTheSize(WidgetSize size, string[] codes)
    {
        var data = Build(Input(size));

        Assert.Equal(WidgetDataBuilder.HostName(size), data.Size);
        Assert.Equal(codes, data.Rows.Select(r => r.Code));
        Assert.True(data.HasRows);
    }

    [Fact]
    public void Build_FewerFavoritesThanSize_AllShown()
    {
        var data = Build(Input(WidgetSize.Large, [Usd, Gbp]));

        Assert.Equal(["USD", "GBP"], data.Rows.Select(r => r.Code));
    }

    [Fact]
    public void Build_NoFavorites_EmptyCard()
    {
        var data = Build(Input(WidgetSize.Medium, []) with { EmptyText = "Ajoutez des favoris" });

        Assert.False(data.HasRows);
        Assert.Empty(data.Rows);
        Assert.Equal("Ajoutez des favoris", data.EmptyText);
        Assert.Equal("1 EUR", data.BaseLabel);
        Assert.Equal("Frankfurter · Rates from 29/11 · synced 2 min ago", data.Footer);
    }

    [Fact]
    public void Build_RefreshText_DefaultAndOverride()
    {
        Assert.Equal("Refresh", Build(Input(WidgetSize.Small)).RefreshText);
        Assert.Equal("Actualiser", Build(Input(WidgetSize.Small) with { RefreshText = "Actualiser" }).RefreshText);
        Assert.Contains("\"refreshText\":\"Actualiser\"",
            WidgetDataBuilder.ToJson(Build(Input(WidgetSize.Small) with { RefreshText = "Actualiser" })));
    }

    [Fact]
    public void Build_HeaderTexts()
    {
        var data = Build(Input(WidgetSize.Medium, amount: 12.5) with { EqualsText = "égale" });

        Assert.Equal("EUR", data.BaseCode);
        Assert.Equal("12,50 EUR", data.BaseLabel);
        Assert.Equal("égale", data.EqualsText);
    }

    [Fact]
    public void Build_RowUp_WithSparkline()
    {
        var row = Build(Input(WidgetSize.Small)).Rows[0];

        Assert.Equal("USD", row.Code);
        Assert.Equal("US dollar", row.Name);
        Assert.Equal("EURUSD", row.Pair);
        Assert.Equal("1,0969", row.Value);
        Assert.Equal("0,4 %", Spaces(row.Change));
        Assert.Equal("up", row.Trend);
        Assert.Equal("▲ 0,4 %", Spaces(row.ChangeText));
        Assert.Equal("Good", row.Color);
        Assert.StartsWith("data:image/svg+xml;base64,", row.Spark);
        Assert.Equal("EUR USD 7 days", row.SparkAlt);
    }

    [Fact]
    public void Build_RowDownAndFlat()
    {
        var rows = Build(Input(WidgetSize.Medium)).Rows;

        Assert.Equal(("down", "▼ 1,2 %", "Attention"), (rows[1].Trend, Spaces(rows[1].ChangeText), rows[1].Color));
        Assert.Equal(("flat", "0,0 %", "Default"), (rows[2].Trend, Spaces(rows[2].ChangeText), rows[2].Color));
        Assert.Equal(string.Empty, rows[1].Spark);
        Assert.Equal(string.Empty, rows[1].SparkAlt);
    }

    [Fact]
    public void Build_ValuesAreRateTimesAmount_WithoutUselessDecimals()
    {
        var rows = Build(Input(WidgetSize.Large, [Irr, Xau, Jpy], amount: 1)).Rows;

        Assert.Equal("2 142 851", Spaces(rows[0].Value));
        Assert.Equal("0,0003857", rows[1].Value);
        Assert.Equal("164,25", rows[2].Value);

        var hundred = Build(Input(WidgetSize.Small, [Usd], amount: 100)).Rows[0];
        Assert.Equal("109,69", hundred.Value);
    }

    [Fact]
    public void Build_MissingRateOrChange_DashAndNoTrend()
    {
        var nan = Quote("SEK", "Swedish krona", 11.5, double.NaN);
        var rows = Build(Input(WidgetSize.Medium, [Unknown, nan])).Rows;

        Assert.Equal("—", rows[0].Value);
        Assert.All(rows, r =>
        {
            Assert.Equal(string.Empty, r.Change);
            Assert.Equal(string.Empty, r.Trend);
            Assert.Equal(string.Empty, r.ChangeText);
            Assert.Equal("Default", r.Color);
        });
    }

    [Fact]
    public void Footer_SmallSize_Short()
    {
        Assert.Equal("Synced 2 min ago", Build(Input(WidgetSize.Small)).FooterShort);
    }

    [Fact]
    public void Footer_StaleSync_DateAndTime()
    {
        var input = Input(WidgetSize.Medium) with
        {
            RatesDate = new DateOnly(2026, 11, 26),
            FetchedAtUtc = new DateTime(2026, 11, 27, 14, 5, 0, DateTimeKind.Utc)
        };
        var data = Build(input);

        Assert.Equal("Frankfurter · Rates from 26/11 · synced on 27/11 at 14:05", data.Footer);
        Assert.Equal("Synced on 27/11 at 14:05", data.FooterShort);
    }

    [Fact]
    public void Footer_RatesFromPreviousYear_FullDate()
    {
        var data = Build(Input(WidgetSize.Medium) with { RatesDate = new DateOnly(2025, 12, 31), FetchedAtUtc = null });

        Assert.Equal("Frankfurter · Rates from 31/12/2025", data.Footer);
        Assert.Equal("Rates from 31/12/2025", data.FooterShort);
    }

    [Fact]
    public void Footer_NoSourceNoDate_SyncCapitalized()
    {
        var data = Build(Input(WidgetSize.Medium) with { SourceName = "  ", RatesDate = null });

        Assert.Equal("Synced 2 min ago", data.Footer);
    }

    [Fact]
    public void Footer_NothingKnown_LastSyncUnknown()
    {
        var input = Input(WidgetSize.Medium) with { RatesDate = null, FetchedAtUtc = null };

        Assert.Equal("Frankfurter · Last sync unknown", Build(input).Footer);
        Assert.Equal("Last sync unknown", Build(input).FooterShort);
        Assert.Equal("Last sync unknown", Build(input with { SourceName = null }).Footer);
    }

    [Fact]
    public void Footer_LocalizedTexts()
    {
        var data = Build(Input(WidgetSize.Medium), FrenchTestSyncTexts.Instance);

        Assert.Equal("Frankfurter · Taux du 29/11 · synchronisé il y a 2 min", data.Footer);
        Assert.Equal("Synchronisé il y a 2 min", data.FooterShort);
    }

    [Fact]
    public void PublicBuild_NullTexts_English_AndBuildJsonMatches()
    {
        var input = Input(WidgetSize.Medium);

        var data = WidgetDataBuilder.Build(input, French);

        Assert.Equal("Synced 2 min ago", data.FooterShort);
        Assert.Equal(WidgetDataBuilder.ToJson(data), WidgetDataBuilder.BuildJson(input, French));
    }

    [Fact]
    public void Build_NullArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => WidgetDataBuilder.Build(null!, French));
        Assert.Throws<ArgumentNullException>(() => WidgetDataBuilder.Build(Input(WidgetSize.Small), null!));
        Assert.Throws<ArgumentNullException>(() => WidgetDataBuilder.Build(Input(WidgetSize.Small) with { Quotes = null! }, French));
    }
}
