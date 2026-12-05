using System.Globalization;
using xRate.Core.Settings;
using xRate.Presentation.Formatting;
using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Dock;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette.Dock;

/// <summary>Right-click menu of a Dock pair: "Copy rate" (separator of the copies) and "Copy sentence"; face unchanged.</summary>
public class DockCopyActionsTests
{
    private static readonly IPaletteTexts Texts = EnglishPaletteTexts.Instance;

    [Fact]
    public void Entry_CarriesTheRawRate_FaceUnchanged()
    {
        DockTickerEntry entry = DockTicker.Entry(Eur, Usd, 1.0834, null, En);

        Assert.Equal(1.0834, entry.Rate);
        Assert.Equal("EUR/USD", entry.Title);
        Assert.Equal("1.0834", entry.Value);
        Assert.Equal(DockPairIds.Of(Eur, Usd), entry.Id);
    }

    [Fact]
    public void Entries_CarryTheRates()
    {
        IReadOnlyList<DockTickerEntry> entries = DockTicker.Entries(Favorites("USD", "GBP"), Rates, null, En);

        Assert.Equal([Rate("EUR", "USD"), Rate("EUR", "GBP")], entries.Select(e => e.Rate));
    }

    [Fact]
    public void Automatic_CopyRateThenSentence()
    {
        DockTickerEntry entry = DockTicker.Entry(Eur, Usd, 1.0834, null, En);

        IReadOnlyList<PaletteAction> actions = DockCopyActions.For(entry, Texts, En, En);

        Assert.Equal([Texts.CopyRate, Texts.CopySentence], Names(actions));
        Assert.All(actions, a => Assert.Equal(PaletteActionKind.CopyText, a.Kind));
        Assert.Equal("1.0834", actions[0].Text);
        Assert.Equal("1 EUR = 1.0834 USD", actions[1].Text);
    }

    [Fact]
    public void Comma_RateCopyFollowsTheSeparator_SentenceKeepsTheDisplayCulture()
    {
        DockTickerEntry entry = DockTicker.Entry(Eur, Jpy, 1234.5678, null, En);
        CultureInfo copy = CopyCulture.Resolve(En, CopyDecimalSeparator.Comma);

        IReadOnlyList<PaletteAction> actions = DockCopyActions.For(entry, Texts, En, copy);

        Assert.Equal("1234,5678", actions[0].Text);
        Assert.Equal("1 EUR = 1,234.5678 JPY", actions[1].Text);
    }

    [Fact]
    public void Period_InFrench()
    {
        DockTickerEntry entry = DockTicker.Entry(Eur, Usd, 1.0834, null, Fr);

        IReadOnlyList<PaletteAction> actions = DockCopyActions.For(entry, Texts, Fr, CopyCulture.Resolve(Fr, CopyDecimalSeparator.Period));

        Assert.Equal("1.0834", actions[0].Text);
        Assert.Equal("1 EUR = 1,0834 USD", actions[1].Text);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(0.0)]
    [InlineData(-1.0)]
    public void NoUsableRate_NoMenu(double? rate)
    {
        DockTickerEntry entry = DockTicker.Entry(Eur, Usd, 1.0, null, En) with { Rate = rate };

        Assert.Empty(DockCopyActions.For(entry, Texts, En, En));
    }

    [Fact]
    public void UnknownRate_EntryWithoutRate_NoMenu()
    {
        DockTickerEntry entry = DockTicker.Entry(Eur, Usd, null, null, En);

        Assert.Null(entry.Rate);
        Assert.Empty(DockCopyActions.For(entry, Texts, En, En));
    }
}
