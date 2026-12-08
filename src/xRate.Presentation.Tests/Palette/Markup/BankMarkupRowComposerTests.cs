using xRate.Core.Models;
using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Markup;
using xRate.Presentation.Palette.Search;
using xRate.Presentation.Tests.Palette.Results;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette.Markup;

/// <summary>Row of a bank markup query (fixture EUR→USD 1.0968).</summary>
public class BankMarkupRowComposerTests
{
    private static PaletteIntent Intent(string text) =>
        BankMarkupReader.TryRead(text, Context(), ResultFixtures.Today)!.ToIntent();

    private static PaletteRow Compose(string text)
    {
        PaletteIntent intent = Intent(text);
        return Assert.Single(BankMarkupRowComposer.Compose(intent, Context(), ResultFixtures.Live(intent)));
    }

    [Fact]
    public void WorseThanMarket_TitleAndCost()
    {
        PaletteRow row = Compose("112 eur = 120 usd");

        Assert.Equal(PaletteRowKind.Result, row.Kind);
        Assert.Equal("Bank rate 1 EUR = 1.0714 USD · 2.3% below market", row.Title);
        Assert.Equal("Market 1.0968 · costs you 2.59 EUR", row.Subtitle);
        Assert.Equal(Eur, row.Icon);
        Assert.Equal(PaletteActionKind.CopyText, row.Primary.Kind);
        Assert.Equal($"{row.Title} · {row.Subtitle}", row.Primary.Text);
        Assert.True(row.WithSyncInfo);
        Assert.NotNull(row.Details);
    }

    [Fact]
    public void BetterThanMarket_ShownHonestly()
    {
        PaletteRow row = Compose("100 eur = 110 usd");

        Assert.Equal("Bank rate 1 EUR = 1.1000 USD · 0.3% above market", row.Title);
        Assert.Equal("Market 1.0968 · saves you 0.29 EUR", row.Subtitle);
    }

    [Fact]
    public void AtMarket_MarketAlone()
    {
        PaletteRow row = Compose("100 eur = 109.68 usd");

        Assert.EndsWith("· same as market", row.Title);
        Assert.Equal("Market 1.0968", row.Subtitle);
    }

    [Fact]
    public void Menu_V1ThenCopiesThenOpen()
    {
        PaletteRow row = Compose("112 eur = 120 usd");

        string[] names = Names(row.More);
        Assert.Equal(V1Menu(withRefresh: true), names[..4]);
        Assert.Contains(row.More, a => a.Kind == PaletteActionKind.CopyText && a.Text == "2.3");
        Assert.Contains(row.More, a => a.Kind == PaletteActionKind.OpenPair);
    }

    [Fact]
    public void LiveRate_NoTag()
    {
        Assert.Empty(Compose("112 eur = 120 usd").Tags);
    }

    [Fact]
    public void MissingRate_ErrorRow()
    {
        PaletteIntent intent = Intent("112 eur = 120 usd");
        var empty = new PaletteRateSet(PaletteRateAcquirer.PairsOf(intent, Context()), new Dictionary<PaletteRatePair, ConversionResult>());

        PaletteRow row = Assert.Single(BankMarkupRowComposer.Compose(intent, Context(), empty));

        Assert.Equal(PaletteRowKind.Error, row.Kind);
    }

    [Fact]
    public void NotAMarkupIntent_Throws()
    {
        PaletteIntent intent = ResultFixtures.Interpret("100 usd to eur");

        Assert.Throws<ArgumentException>(() => BankMarkupRowComposer.Compose(intent, Context(), ResultFixtures.Live(intent)));
    }

    [Fact]
    public void French_DecimalSeparatorAndTexts()
    {
        PaletteIntent intent = Intent("112 eur = 120 usd");
        var context = Context(Fr);

        PaletteRow row = Assert.Single(BankMarkupRowComposer.Compose(intent, context, ResultFixtures.Live(intent)));

        Assert.Contains("2,3", row.Title);
    }
}
