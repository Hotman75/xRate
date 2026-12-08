using xRate.Core.Rates.Adjustments;
using xRate.Presentation.Conversions;
using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Details;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette.Results;

/// <summary>Copy rate, Copy sentence, Copy receipt and Create alert of a single-pair result row.</summary>
public class ResultCopyVariantsTests
{
    private static readonly ReceiptRatesInfo Info =
        new(new DateOnly(2026, 12, 4), "Frankfurter", new DateTimeOffset(2026, 12, 5, 14, 30, 0, TimeSpan.FromHours(1)));

    private static readonly PaletteAction Existing = PaletteActions.Copy("Copy with code", "108.34 USD");

    private static PaletteRow Row(PaletteDetailsSeed? seed, PaletteRowKind kind = PaletteRowKind.Result) =>
        new(kind, "108.34 USD", "1 EUR = 1.0834 USD", null, Existing, [Existing], [], Details: seed);

    [Fact]
    public void Apply_SinglePair_AppendsTheFourActionsAfterTheMenu()
    {
        PaletteRow row = ResultCopyVariants.Apply(Row(new PaletteDetailsSeed(Eur, Usd, 100, 1.0834)), null, Info, Context());

        Assert.Equal(5, row.More.Count);
        Assert.Same(Existing, row.More[0]);
        Assert.Equal(["Copy Rate", "Copy sentence", "Copy receipt", "Create alert"], Names(row.More.Skip(1).ToList()));
        Assert.Equal("1.0834", row.More[1].Text);
        Assert.Equal("100.00 EUR = 108.34 USD", row.More[2].Text);
        PaletteAction alert = row.More[4];
        Assert.Equal(PaletteActionKind.OpenLink, alert.Kind);
        Assert.Equal("xrate://alert?from=EUR&to=USD&rate=1.0834", alert.Text);
        Assert.Equal((Eur, Usd), (alert.Base!.Value, alert.Quote!.Value));
    }

    [Fact]
    public void Apply_CopyRateAlreadyInTheMenu_NotDuplicated()
    {
        PaletteAction copyRate = PaletteActions.Copy("Copy Rate", "1.0834") with { Shortcut = PaletteShortcuts.CopyRate };
        PaletteRow source = Row(new PaletteDetailsSeed(Eur, Usd, 100, 1.0834)) with { More = [Existing, copyRate] };

        PaletteRow row = ResultCopyVariants.Apply(source, null, Info, Context());

        Assert.Single(row.More, a => a.Shortcut == PaletteShortcuts.CopyRate);
        Assert.Equal(["Copy with code", "Copy Rate", "Copy sentence", "Copy receipt", "Create alert"], Names(row.More));
    }

    [Fact]
    public void Apply_Receipt_IsDatedWithTheRatesAndProvider()
    {
        PaletteRow row = ResultCopyVariants.Apply(Row(new PaletteDetailsSeed(Eur, Usd, 100, 1.0834)), null, Info, Context());
        string[] lines = row.More[3].Text!.Split(Environment.NewLine);

        Assert.Equal(4, lines.Length);
        Assert.Equal(ConversionReceiptFormatter.Format(ResultCopyVariants.ReceiptOf(new PaletteDetailsSeed(Eur, Usd, 100, 1.0834), null, Info), new PaletteReceiptTexts(Context().Texts), En), row.More[3].Text);
        Assert.Contains("2026", lines[0], StringComparison.Ordinal);
        Assert.Equal("100.00 EUR = 108.34 USD", lines[1]);
        Assert.Equal("1 EUR = 1.0834 USD", lines[2]);
        Assert.Equal("Rates of Dec 4, 2026 · Frankfurter", lines[3]);
    }

    [Fact]
    public void Apply_Fee_ReceiptMentionsIt_AlertUsesTheMarketRate()
    {
        var seed = new PaletteDetailsSeed(Eur, Usd, 100, 1.0, MarketRate: 1.0834, FeePercent: 2.5);
        PaletteRow row = ResultCopyVariants.Apply(Row(seed), new RateAdjustment(2.5, []), Info, Context());

        Assert.Contains("2.5%", row.More[3].Text, StringComparison.Ordinal);
        Assert.EndsWith("rate=1.0834", row.More[4].Text, StringComparison.Ordinal);
    }

    [Fact]
    public void ReceiptOf_DatedConversion_UsesTheConversionDate()
    {
        var seed = new PaletteDetailsSeed(Eur, Usd, 100, 1.08, AsOf: new DateOnly(2024, 3, 1));
        Assert.Equal(new DateOnly(2024, 3, 1), ResultCopyVariants.ReceiptOf(seed, null, Info).RatesDate);
    }

    [Fact]
    public void ReceiptOf_CustomRate_Flagged()
    {
        var adjustment = new RateAdjustment(0, [new CustomRate(Eur, Usd, 1.1)]);
        ConversionReceipt receipt = ResultCopyVariants.ReceiptOf(new PaletteDetailsSeed(Eur, Usd, 100, 1.1), adjustment, Info);
        Assert.True(receipt.UsesCustomRate);
        Assert.Contains("custom rate", ResultCopyVariants.Apply(Row(new PaletteDetailsSeed(Eur, Usd, 100, 1.1)), adjustment, Info, Context()).More[3].Text, StringComparison.Ordinal);
    }

    [Fact]
    public void Apply_NoDetails_SamePairOrRateRow_Unchanged()
    {
        PaletteContext context = Context();
        PaletteRow noSeed = Row(null);
        PaletteRow samePair = Row(new PaletteDetailsSeed(Eur, Eur, 100, 1));
        PaletteRow rateRow = Row(new PaletteDetailsSeed(Eur, Usd, 100, 1.0834), PaletteRowKind.Rate);

        Assert.Same(noSeed, ResultCopyVariants.Apply(noSeed, null, Info, context));
        Assert.Same(samePair, ResultCopyVariants.Apply(samePair, null, Info, context));
        Assert.Same(rateRow, ResultCopyVariants.Apply(rateRow, null, Info, context));
    }
}
