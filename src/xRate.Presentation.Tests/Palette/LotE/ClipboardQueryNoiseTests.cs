using xRate.Core.Parsing;
using xRate.Presentation.Palette;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette.LotE;

/// <summary>Noisy clipboard text (labels, symbols, non-breaking spaces, trailing words) read as a conversion.</summary>
public class ClipboardQueryNoiseTests
{
    private static readonly DateOnly Today = new(2026, 11, 30);

    private static (double Amount, string Currency) Read(string clipboard)
    {
        string? query = ClipboardQuery.Resolve(clipboard, Context(), Today);
        Assert.NotNull(query);
        PaletteIntent intent = PaletteInterpreter.Interpret(query, Context(), Today);
        Assert.True(ClipboardQuery.IsUnderstood(intent), $"'{clipboard}' -> '{query}' not understood");
        var term = Assert.Single(intent.Query!.Terms);
        return (term.Amount, term.Currency!.Value.Value);
    }

    [Theory]
    [InlineData("Total: $1,234.56 USD", 1234.56, "USD")]
    [InlineData("$1,234.56 USD", 1234.56, "USD")]
    [InlineData("Amount due: 1.234,56 EUR", 1234.56, "EUR")]
    [InlineData("Price 49.99 EUR incl. VAT", 49.99, "EUR")]
    [InlineData("€12.50.", 12.50, "EUR")]
    [InlineData("1 234,56 €", 1234.56, "EUR")]
    [InlineData("1 234,56 €", 1234.56, "EUR")]
    [InlineData("US$ 50", 50, "USD")]
    [InlineData("C$20", 20, "CAD")]
    [InlineData("¥ 1,000", 1000, "JPY")]
    [InlineData("EUR: 12", 12, "EUR")]
    public void Resolve_NoisyText_ReadsTheAmount(string clipboard, double amount, string currency)
    {
        (double readAmount, string readCurrency) = Read(clipboard);

        Assert.Equal(amount, readAmount, 6);
        Assert.Equal(currency, readCurrency);
    }

    [Theory]
    [InlineData("100 usd to eur")]
    [InlineData("100 usd")]
    [InlineData("$50")]
    public void Resolve_CleanQuery_Unchanged(string clipboard) =>
        Assert.Equal(clipboard, ClipboardQuery.Resolve(clipboard, Context(), Today));

    [Fact]
    public void Resolve_NothingToRead_KeepsTheLine() =>
        Assert.Equal("hello world", ClipboardQuery.Resolve("hello world", Context(), Today));

    [Fact]
    public void Resolve_Empty_Null() => Assert.Null(ClipboardQuery.Resolve("  \r\n", Context(), Today));

    [Theory]
    [InlineData("$1,234.56 USD", "1,234.56 USD|$1,234.56")]
    [InlineData("Price 49.99 EUR incl", "49.99 EUR")]
    [InlineData("pay €5 now", "5 now|€5")]
    [InlineData("-$50.00", "-$50.00")]
    [InlineData("no money here 42", "")]
    public void Candidates(string line, string expected) =>
        Assert.Equal(expected, string.Join('|', ClipboardQuery.Candidates(line)));

    [Fact]
    public void Resolve_SeveralTermsOrTarget_KeepsTheLine()
    {
        Assert.Equal("100 usd + 50 gbp", ClipboardQuery.Resolve("100 usd + 50 gbp", Context(), Today));
        Assert.Equal("100 usd to eur", ClipboardQuery.Resolve("Total: 100 usd to eur", Context(), Today));
    }

    [Theory]
    [InlineData("15% of 200 EUR")]
    [InlineData("15% 200 EUR")]
    [InlineData("100 EUR + 20%")]
    [InlineData("100 + 50 EUR")]
    [InlineData("2 * 50 EUR")]
    [InlineData("100 EUR + 20% to USD")]
    public void Resolve_ComputationOfTheSharedParser_KeepsTheWholeLine(string clipboard)
    {
        Assert.False(PaletteInterpreter.Interpret(clipboard, Context(), Today).FromLegacyParser);
        Assert.Equal(clipboard, ClipboardQuery.Resolve(clipboard, Context(), Today));
    }

    [Fact]
    public void Resolve_ReadDelegate_MisreadOnlyWhenAllowed()
    {
        static ConversionQuery? Read(string q) => q == "49.99 EUR"
            ? new ConversionQuery([new ConversionTerm(49.99, Eur)], null, q)
            : new ConversionQuery([new ConversionTerm(4999, Eur)], null, q);

        Assert.Equal("49.99 EUR", ClipboardQuery.Resolve("x 49.99 EUR", Read));
        Assert.Equal("49.99 EUR", ClipboardQuery.Resolve("x 49.99 EUR", Read, _ => true));
        Assert.Equal("x 49.99 EUR", ClipboardQuery.Resolve("x 49.99 EUR", Read, _ => false));
    }

    [Theory]
    [InlineData("Invoice 2026 49.99 EUR", 49.99, "EUR")]
    [InlineData("Room 12, 49.99 EUR", 49.99, "EUR")]
    [InlineData("EUR -50", -50, "EUR")]
    [InlineData("Refund EUR -50", -50, "EUR")]
    [InlineData("Refund $-50", -50, "USD")]
    [InlineData("Paid 25 USDT today", 25, "USDT")]
    [InlineData("Tax: 50 EUR", 50, "EUR")]
    public void Resolve_PrecedingNumbersSignsAndLongCodes(string clipboard, double amount, string currency)
    {
        (double readAmount, string readCurrency) = Read(clipboard);

        Assert.Equal(amount, readAmount, 6);
        Assert.Equal(currency, readCurrency);
    }

    [Fact]
    public void Resolve_SpaceGroupedNumber_French_IsOneNumber()
    {
        Assert.Equal("1 500 EUR", ClipboardQuery.Resolve("1 500 EUR", Context(Fr), Today));
        PaletteIntent intent = PaletteInterpreter.Interpret("1 500 EUR", Context(Fr), Today);
        Assert.Equal(1500, Assert.Single(intent.Query!.Terms).Amount, 6);
    }

    [Fact]
    public void Resolve_SpaceGroupedNumberAfterAWord_French_ReadsAnAmountInEuros()
    {
        string? query = ClipboardQuery.Resolve("Page 1 500 EUR", Context(Fr), Today);
        PaletteIntent intent = PaletteInterpreter.Interpret(query, Context(Fr), Today);

        Assert.True(ClipboardQuery.IsUnderstood(intent));
        ConversionTerm term = Assert.Single(intent.Query!.Terms);
        Assert.True(term.Amount is 1500 or 500, $"read {term.Amount}");
        Assert.Equal("EUR", term.Currency!.Value.Value);
    }

    [Fact]
    public void Resolve_LongReadingFails_RetriesTheShorterSuffix()
    {
        // The long "1 500 EUR" is not understood here: the suffix "500 EUR" is used.
        static ConversionQuery? Read(string q) => q == "500 EUR"
            ? new ConversionQuery([new ConversionTerm(500, Eur)], null, q)
            : null;

        Assert.Equal("500 EUR", ClipboardQuery.Resolve("Page 1 500 EUR", Read));
    }

    [Theory]
    [InlineData("Tax: 50", "50")]
    [InlineData("Net: 45", "45")]
    [InlineData("EUR: 12", "EUR 12")]
    [InlineData("usd: 12", "usd 12")]
    public void Normalize_ThreeLetterLabel_KeptOnlyWhenACode(string clipboard, string expected) =>
        Assert.Equal(expected, ClipboardQuery.Normalize(clipboard));

    [Theory]
    [InlineData("Invoice 2026 49.99 EUR", "49.99 EUR")]
    [InlineData("Room 12, 49.99 EUR", "49.99 EUR")]
    [InlineData("Page 1 500 EUR", "1 500 EUR|500 EUR")]
    [InlineData("EUR -50", "-50 EUR")]
    [InlineData("$-50", "-$50")]
    [InlineData("25 USDT", "25 USDT")]
    [InlineData("USDT 25", "25 USDT")]
    [InlineData("Total 50 EUR", "50 EUR")]
    [InlineData("Room 12", "")]
    public void Candidates_Boundaries(string line, string expected) =>
        Assert.Equal(expected, string.Join('|', ClipboardQuery.Candidates(line)));

    [Fact]
    public void IsUnderstood_RedundantCode_False()
    {
        PaletteIntent intent = PaletteInterpreter.Interpret("$12 USD", Context(), Today);
        Assert.False(ClipboardQuery.IsUnderstood(intent));
    }
}
