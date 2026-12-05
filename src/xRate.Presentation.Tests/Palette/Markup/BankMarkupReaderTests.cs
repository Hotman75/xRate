using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Markup;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette.Markup;

/// <summary>Reading of "&lt;paid&gt; = &lt;received&gt;" (bank markup) and its rescue of error intents only.</summary>
public class BankMarkupReaderTests
{
    private static readonly DateOnly Today = new(2026, 12, 5);

    [Theory]
    [InlineData("112 eur = 120 usd")]
    [InlineData("112 EUR=120 USD")]
    [InlineData("  112 eur ＝ 120 usd  ")]
    public void Reads_PaidThenReceived(string text)
    {
        BankMarkupQuery? query = BankMarkupReader.TryRead(text, Context(), Today);

        Assert.NotNull(query);
        Assert.Equal(112, query.Paid);
        Assert.Equal(Eur, query.PaidCurrency);
        Assert.Equal(120, query.Received);
        Assert.Equal(Usd, query.ReceivedCurrency);
        Assert.Null(query.AsOf);
        Assert.Equal(text.Trim(), query.Expression);
    }

    [Fact]
    public void Reads_Symbols()
    {
        BankMarkupQuery? query = BankMarkupReader.TryRead("112€ = 120$", Context(), Today);

        Assert.NotNull(query);
        Assert.Equal(Eur, query.PaidCurrency);
        Assert.Equal(Usd, query.ReceivedCurrency);
    }

    [Fact]
    public void Reads_DateClause()
    {
        BankMarkupQuery? query = BankMarkupReader.TryRead("112 eur = 120 usd on 2024-03-01", Context(), Today);

        Assert.NotNull(query);
        Assert.Equal(new DateOnly(2024, 3, 1), query.AsOf);
    }

    [Theory]
    [InlineData("112 eur = 120 usd on 2024-03-01")]
    [InlineData("112€ = 120$ on 2024-03-01")]
    [InlineData("112 eur on 2024-03-01 = 120 usd")]
    public void Reads_DateClause_OnEitherSide(string text)
    {
        BankMarkupQuery? query = BankMarkupReader.TryRead(text, Context(), Today);

        Assert.NotNull(query);
        Assert.Equal(112, query.Paid);
        Assert.Equal(Eur, query.PaidCurrency);
        Assert.Equal(120, query.Received);
        Assert.Equal(Usd, query.ReceivedCurrency);
        Assert.Equal(new DateOnly(2024, 3, 1), query.AsOf);
    }

    [Fact]
    public void Rejects_ADateOnBothSides()
    {
        Assert.Null(BankMarkupReader.TryRead("112 eur on 2024-03-01 = 120 usd on 2024-03-02", Context(), Today));
    }

    [Theory]
    [InlineData("")]
    [InlineData("112 eur")]
    [InlineData("100 usd = eur")]          // conversion, no received amount
    [InlineData("112 eur to 120 usd")]     // only "=" separates the sides
    [InlineData("112 eur = 120 eur")]      // same currency
    [InlineData("112 eur = 120 usd = 3 gbp")]
    [InlineData("0 eur = 120 usd")]
    [InlineData("112 = 120 usd")]          // paid currency not named
    [InlineData("112 eur + 3 eur = 120 usd")]
    [InlineData("100 usd = eur on 2024-03-01")]   // date digits are not a received amount
    [InlineData("100 usd = eur on 1/3")]
    [InlineData("100 usd = eur +5%")]            // implicit 1 + 5% is not a received amount
    [InlineData("100 usd = 5% eur")]
    [InlineData("100 usd = 2*60 eur")]           // expressions are not amounts as typed
    public void Rejects(string text)
    {
        Assert.Null(BankMarkupReader.TryRead(text, Context(), Today));
    }

    [Fact]
    public void Apply_ReplacesTheConversionThatDroppedTheReceivedAmount()
    {
        PaletteIntent intent = PaletteInterpreter.Interpret("112 eur = 120 usd", Context(), Today);
        Assert.Null(intent.BankMarkup);

        PaletteIntent rescued = BankMarkupReader.Apply(intent, "112 eur = 120 usd", Context(), Today);

        Assert.Equal(PaletteIntentKind.Convert, rescued.Kind);
        Assert.NotNull(rescued.BankMarkup);
        Assert.Equal(Usd, rescued.Query!.Target);
        Assert.Equal(112, Assert.Single(rescued.Query.Terms).Amount);
    }

    [Theory]
    [InlineData("100 usd = eur")]
    [InlineData("100 usd to eur")]
    [InlineData("112 eur = 120 eur")]
    [InlineData("100 usd + 50 gbp")]
    [InlineData("100 usd = eur on 2024-03-01")]
    [InlineData("100 usd = eur on 1/3")]
    [InlineData("100 usd = eur +5%")]
    public void Apply_KeepsEveryOtherQuery(string text)
    {
        PaletteIntent intent = PaletteInterpreter.Interpret(text, Context(), Today);

        PaletteIntent applied = BankMarkupReader.Apply(intent, text, Context(), Today);

        Assert.Same(intent, applied);
        Assert.Null(applied.BankMarkup);
    }
}
