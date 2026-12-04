using xRate.Core.Rates.Adjustments;
using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Search;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette;

/// <summary>Phase 7b §2.1 et §2.2 : frais, taux perso et date dans la palette (montants et tags).</summary>
public class PaletteAdjustmentsTests
{
    private static readonly DateOnly Today = new(2026, 11, 30);
    private static readonly RateAdjustment Fee = new(2.5, []);
    private static readonly RateAdjustment Custom = new(2.5, [new CustomRate(Usd, Eur, 0.9)]);

    private static PaletteIntent Intent(string query) => PaletteInterpreter.Interpret(query, Context(), Today);

    [Fact]
    public void Decorate_None_ReturnsSameLookup()
    {
        Assert.Same(Rates, PaletteAdjustments.Decorate(Rates, RateAdjustment.None));
        Assert.Same(Rates, PaletteAdjustments.Decorate(Rates, null));
    }

    [Fact]
    public void Decorate_Fee_AppliesToResult()
    {
        PaletteIntent intent = Intent("100 eur to usd");
        PaletteComputation computation = PaletteCalculator.Compute(intent, Context(), PaletteAdjustments.Decorate(Rates, Fee));

        Assert.Equal(100 * 1.0968 * 0.975, computation.Total!.Value, 1e-9);
    }

    [Fact]
    public void Decorate_CustomRate_BothWaysWithoutFee()
    {
        PaletteRateLookup lookup = PaletteAdjustments.Decorate(Rates, Custom);

        Assert.Equal(0.9, lookup("USD", "EUR")!.Value, 1e-12);
        Assert.Equal(1 / 0.9, lookup("EUR", "USD")!.Value, 1e-12);
        Assert.Equal(Rate("EUR", "GBP")!.Value * 0.975, lookup("EUR", "GBP")!.Value, 1e-12);
    }

    [Fact]
    public void Tags_FeeCustomAndDate()
    {
        IReadOnlyList<PaletteRatePair> pairs = [new(Usd, Eur), new(Gbp, Eur)];

        Assert.Empty(PaletteAdjustments.Tags(pairs, RateAdjustment.None, null, null, Context()));
        Assert.Equal(["incl. 2.5% fee"], PaletteAdjustments.Tags([new(Gbp, Eur)], Fee, null, null, Context()));
        Assert.Equal(["custom rate"], PaletteAdjustments.Tags([new(Usd, Eur)], Custom, null, null, Context()));
        Assert.Equal(["custom rate", "incl. 2.5% fee"], PaletteAdjustments.Tags(pairs, Custom, null, null, Context()));
        Assert.Equal(["rate of Mar 1, 2024"], PaletteAdjustments.Tags(pairs, null, new DateOnly(2024, 3, 1), null, Context()));
        Assert.Equal(["rate of Feb 29, 2024"], PaletteAdjustments.Tags(pairs, null, new DateOnly(2024, 3, 1), new DateOnly(2024, 2, 29), Context()));
    }

    [Fact]
    public void Tags_Dated_IgnoresCustomRate_KeepsFee()
    {
        Assert.Equal(["incl. 2.5% fee", "rate of Mar 1, 2024"],
            PaletteAdjustments.Tags([new(Usd, Eur)], Custom, new DateOnly(2024, 3, 1), null, Context()));
    }

    [Fact]
    public void Tags_FeePercent_UsesCultureSeparator()
    {
        Assert.Equal(["incl. 2,5% fee"], PaletteAdjustments.Tags([new(Gbp, Eur)], Fee, null, null, Context(Fr)));
    }

    [Fact]
    public void Composer_TagsOnResultAndRateRows()
    {
        PaletteIntent intent = Intent("100 gbp to eur");
        PaletteComputation computation = PaletteCalculator.Compute(intent, Context(), Rates);

        var rows = ConversionRowComposer.Result(intent, computation, Context(), Favorites("USD"), ["incl. 2.5% fee"]);

        Assert.Equal(["incl. 2.5% fee"], rows[0].Tags);
        Assert.Equal(["incl. 2.5% fee"], rows[1].Tags);
        Assert.Empty(ConversionRowComposer.Result(intent, computation, Context(), Favorites("USD"))[0].Tags);
    }

    [Fact]
    public void Composer_DatedMissingRate_NamesCodeAndDate()
    {
        PaletteIntent intent = Intent("1 btc to eur on 2024-03-01");
        PaletteComputation computation = PaletteCalculator.Compute(intent, Context(), NoRates);

        var rows = ConversionRowComposer.Result(intent, computation, Context(), Favorites("USD"), []);

        Assert.Equal(PaletteRowKind.Error, rows[0].Kind);
        Assert.Equal("No rate for BTC on Mar 1, 2024", rows[0].Title);
    }

    [Theory]
    [InlineData("100 usd on 2027-01-01", PaletteErrorKind.DateInFuture, "Date is in the future")]
    [InlineData("100 usd on 1990-01-01", PaletteErrorKind.DateTooOld, "No rates before Jan 4, 1999")]
    public void DateErrors_HaveTheirTexts(string query, PaletteErrorKind kind, string title)
    {
        PaletteIntent intent = Intent(query);

        Assert.Equal(kind, intent.Error);
        Assert.Equal(title, ConversionRowComposer.Pending(intent, Context())[0].Title);
    }

    [Fact]
    public void TodayClause_IsCurrentRates()
    {
        Assert.Null(Intent("100 usd to eur on 2026-11-30").Query!.AsOf);
    }
}
