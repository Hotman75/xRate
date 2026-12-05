using System.Globalization;
using xRate.Core.Charting;
using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Presentation.Palette.Dock;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette.Dock;

/// <summary>Dock band texts ("EUR/USD", "1.0834 ▲0.42 %") and the stable ids of a pinned pair.</summary>
public class DockTickerTests
{
    private const char Fs = DockTicker.FigureSpace;

    private static RateSeries Series(CurrencyCode quote, params double[] rates) =>
        new(Eur, quote, [.. rates.Select((r, i) => new RatePoint(new DateOnly(2026, 12, 1).AddDays(i), r))], false);

    private static Trend TrendOf(double from, double to) =>
        TrendCalculator.Compute([new RatePoint(new DateOnly(2026, 12, 3), from), new RatePoint(new DateOnly(2026, 12, 4), to)])!.Value;

    [Fact]
    public void Title_Pair() => Assert.Equal("EUR/USD", DockTicker.Title(Eur, Usd));

    [Fact]
    public void Value_Up_FigureSpaces()
    {
        string value = DockTicker.Value(1.0834, TrendOf(1.0789, 1.0834), En);
        Assert.Equal($"1.0834{Fs}▲0.42{Fs}%", value);
    }

    [Fact]
    public void Value_Down_FrenchDecimalSeparator()
    {
        string value = DockTicker.Value(1.0834, TrendOf(1.0880, 1.0834), Fr);
        Assert.Equal($"1,0834{Fs}▼0,42{Fs}%", value);
    }

    [Fact]
    public void Value_Flat_NoArrow() =>
        Assert.Equal($"1.0834{Fs}0.00{Fs}%", DockTicker.Value(1.0834, TrendOf(1.0834, 1.0834), En));

    [Fact]
    public void Value_NoChange_RateOnly() => Assert.Equal("1.0834", DockTicker.Value(1.0834, null, En));

    [Fact]
    public void Value_NoRate_Dash() => Assert.Equal("—", DockTicker.Value(null, TrendOf(1, 2), En));

    [Fact]
    public void DayChange_LastTwoDays()
    {
        Trend? change = DockTicker.DayChange(Series(Usd, 1.00, 1.05, 1.10));
        Assert.Equal(1.05, change!.Value.From.Rate);
        Assert.Equal(TrendDirection.Up, change.Value.Direction);
        Assert.Null(DockTicker.DayChange(Series(Usd, 1.0)));
        Assert.Null(DockTicker.DayChange(null));
    }

    [Fact]
    public void Entries_FavoritesFromTheSource_CappedSourceSkipped()
    {
        var favorites = Favorites("USD", "EUR", "GBP", "JPY", "CHF", "BTC", "USD", "CAD");
        var series = new Dictionary<string, RateSeries> { ["USD"] = Series(Usd, 1.0900, 1.0968) };

        IReadOnlyList<DockTickerEntry> entries = DockTicker.Entries(favorites, Rates, series, En);

        Assert.Equal(DockTicker.MaxEntries, entries.Count);
        Assert.Equal(["EUR/USD", "EUR/GBP", "EUR/JPY", "EUR/CHF", "EUR/BTC"], entries.Select(e => e.Title));
        Assert.Equal("com.hotman.xrate.pair.EUR-USD", entries[0].Id);
        Assert.StartsWith($"1.0968{Fs}▲", entries[0].Value, StringComparison.Ordinal);
        Assert.Equal(TrendDirection.Up, entries[0].Direction);
        Assert.Null(entries[1].Direction);
    }

    [Fact]
    public void Entries_Unavailable_Empty() => Assert.Empty(DockTicker.Entries(Unavailable("USD"), Rates, null, En));

    [Theory]
    [InlineData("com.hotman.xrate.pair.EUR-USD", "EUR", "USD")]
    [InlineData("com.hotman.xrate.pair.BTC-XAU", "BTC", "XAU")]
    public void PairIds_RoundTrip(string id, string from, string to)
    {
        Assert.True(DockPairIds.TryParse(id, out CurrencyCode f, out CurrencyCode t));
        Assert.Equal((from, to), (f.Value, t.Value));
        Assert.Equal(id, DockPairIds.Of(f, t));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("com.hotman.xrate.clipboard")]
    [InlineData("com.hotman.xrate.pair.")]
    [InlineData("com.hotman.xrate.pair.EUR")]
    [InlineData("com.hotman.xrate.pair.EUR-")]
    [InlineData("com.hotman.xrate.pair.EUR-EUR")]
    [InlineData("com.hotman.xrate.pair.E!R-USD")]
    public void PairIds_Invalid(string? id) => Assert.False(DockPairIds.TryParse(id, out _, out _));
}
