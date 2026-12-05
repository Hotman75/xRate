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

    [Fact]
    public void IsUnderstood_RedundantCode_False()
    {
        PaletteIntent intent = PaletteInterpreter.Interpret("$12 USD", Context(), Today);
        Assert.False(ClipboardQuery.IsUnderstood(intent));
    }
}
