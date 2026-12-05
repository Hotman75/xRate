using System.Globalization;
using xRate.Core.Currencies;
using xRate.Presentation.Palette;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette;

public class PaletteInterpreterTests
{
    // Examples, en-US and fr-FR.

    public static TheoryData<string, string, string> Section2 => new()
    {
        { "en-US", "100 usd eur", "100|USD|EUR" },
        { "fr-FR", "100 usd eur", "100|USD|EUR" },
        { "en-US", "100 usd to eur", "100|USD|EUR" },
        { "fr-FR", "100 usd to eur", "100|USD|EUR" },
        { "en-US", "50 € en yens", "50|EUR|JPY" },
        { "fr-FR", "50 € en yens", "50|EUR|JPY" },
        { "en-US", "$100", "100|USD|USD" },
        { "fr-FR", "$100", "100|USD|USD" },
        { "en-US", "usdeur", "1|USD|EUR" },
        { "fr-FR", "usdeur", "1|USD|EUR" },
        { "en-US", "100", "100|EUR|USD" },
        { "fr-FR", "100", "100|EUR|USD" },
        { "en-US", "usd", "1|USD|USD" },
        { "fr-FR", "usd", "1|USD|USD" },
        { "en-US", "1 btc", "1|BTC|USD" },
        { "fr-FR", "1 btc", "1|BTC|USD" },
        { "en-US", "20 usdt eur", "20|USDT|EUR" },
        { "fr-FR", "20 usdt eur", "20|USDT|EUR" },
        { "en-US", "10+5% usd to eur", "10.5|USD|EUR" },
        { "fr-FR", "10+5% usd to eur", "10.5|USD|EUR" },
        { "en-US", "2*(3+4) eur", "14|EUR|USD" },
        { "fr-FR", "2*(3+4) eur", "14|EUR|USD" },
        { "en-US", "100 usd + 50 eur in gbp", "terms:2" },
        { "fr-FR", "100 usd + 50 eur in gbp", "terms:2" },
        { "en-US", "10/0", "error:DivisionByZero" },
        { "fr-FR", "10/0", "error:DivisionByZero" },
        { "en-US", "9999999999999 usd", "error:AmountTooHigh" },
        { "fr-FR", "9999999999999 usd", "error:AmountTooHigh" },
        { "en-US", "100 xyz", "error:UnknownCurrency" },
        { "fr-FR", "100 xyz", "error:UnknownCurrency" },
        { "en-US", "5 pesos", "error:AmbiguousCurrency" },
        { "fr-FR", "5 pesos", "error:AmbiguousCurrency" },
        { "en-US", "100 usd to eur on 2024-03-01", "100|USD|EUR" },
        { "fr-FR", "100 usd to eur on 2024-03-01", "100|USD|EUR" },
    };

    [Theory]
    [MemberData(nameof(Section2))]
    public void Interpret_Section2Examples(string culture, string query, string expected) =>
        Assert.Equal(expected, PaletteV1CorpusTests.Read(query, CultureInfo.GetCultureInfo(culture)));

    [Fact]
    public void Interpret_CultureDecimals_ReadInTheCulture()
    {
        Assert.Equal("1234.5|USD|EUR", PaletteV1CorpusTests.Read("1,234.5 usd eur", En));
        Assert.Equal("1234.5|USD|EUR", PaletteV1CorpusTests.Read("1 234,5 usd eur", Fr));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Interpret_Blank_IsEmpty(string? text)
    {
        PaletteIntent intent = PaletteInterpreter.Interpret(text, Context());
        Assert.Equal(PaletteIntentKind.Empty, intent.Kind);
        Assert.Null(intent.Query);
        Assert.Null(intent.Error);
    }

    [Fact]
    public void Interpret_KeepsQueryAsTyped_DefaultsAppliedLater()
    {
        PaletteIntent intent = PaletteInterpreter.Interpret("100", Context());
        Assert.Equal(PaletteIntentKind.Convert, intent.Kind);
        Assert.Null(intent.Query!.Target);
        Assert.Null(intent.Query.Terms[0].Currency);
        Assert.Equal("100", intent.Query.Expression);
    }

    [Fact]
    public void Interpret_DefaultsComeFromContext()
    {
        var context = new PaletteContext(En, Gbp, Jpy, EnglishPaletteTexts.Instance);
        PaletteIntent intent = PaletteInterpreter.Interpret("100", context);
        Assert.Equal(Gbp, PaletteDefaults.SourceOf(intent.Query!.Terms[0], context));
        Assert.Equal(Jpy, PaletteDefaults.TargetOf(intent.Query, context));
    }

    [Theory]
    [InlineData("usd eur 100", "100|USD|EUR")]
    [InlineData("100 usd to", "100|USD|USD")]
    public void Interpret_MalformedForNewParser_RescuedByV1(string query, string expected)
    {
        PaletteIntent intent = PaletteInterpreter.Interpret(query, Context());
        Assert.True(intent.FromLegacyParser);
        Assert.Equal(expected, PaletteV1CorpusTests.Read(query, En));
    }

    [Theory]
    [InlineData("100 usd eur")]
    [InlineData("100 usd eur gbp")] // several implicit targets (v1 read only the first one)
    [InlineData("100")]
    [InlineData("50 € en yens")]
    public void Interpret_UnderstoodByNewParser_NotFromLegacy(string query) =>
        Assert.False(PaletteInterpreter.Interpret(query, Context()).FromLegacyParser);

    [Fact]
    public void Interpret_BothParsersFail_ErrorOfNewParser()
    {
        PaletteIntent intent = PaletteInterpreter.Interpret("*", Context());
        Assert.Equal(PaletteIntentKind.Error, intent.Kind);
        Assert.Equal(PaletteErrorKind.AmountError, intent.Error);
        Assert.Null(intent.ErrorDetail);
    }

    [Fact]
    public void Interpret_MalformedButV1AmountOverLimit_AmountTooHigh() =>
        // New parser: syntax error (two currencies before the target); v1: amount over the limit.
        Assert.Equal(PaletteErrorKind.AmountTooHigh, PaletteInterpreter.Interpret("9999999999999 usd eur gbp", Context()).Error);

    [Theory]
    [InlineData("1000000000000 usd")]
    [InlineData("-1000000000000 usd")]
    public void Interpret_AtTheV1Limit_Accepted(string query) =>
        Assert.Equal(PaletteIntentKind.Convert, PaletteInterpreter.Interpret(query, Context()).Kind);

    [Theory]
    [InlineData("1000000000001 usd")]
    [InlineData("99999999*99999999")]
    public void Interpret_OverTheV1Limit_AmountTooHigh(string query) =>
        Assert.Equal(PaletteErrorKind.AmountTooHigh, PaletteInterpreter.Interpret(query, Context()).Error);

    [Fact]
    public void Interpret_Ambiguous_KeepsTheWord()
    {
        PaletteIntent intent = PaletteInterpreter.Interpret("5 pesos", Context());
        Assert.Equal(PaletteErrorKind.AmbiguousCurrency, intent.Error);
        Assert.Equal("pesos", intent.ErrorDetail);
    }

    [Fact]
    public void Interpret_ConnectorWithoutAnything_MissingTarget() =>
        Assert.Equal(PaletteErrorKind.MissingTarget, PaletteInterpreter.Interpret("to", Context()).Error);

    [Fact]
    public void Interpret_NoDefaultTarget_MissingTarget()
    {
        var context = new PaletteContext(En, Eur, default, EnglishPaletteTexts.Instance);
        Assert.Equal(PaletteErrorKind.MissingTarget, PaletteInterpreter.Interpret("100 usd", context).Error);
        Assert.Equal(PaletteIntentKind.Convert, PaletteInterpreter.Interpret("100 usd to eur", context).Kind);
    }

    [Fact]
    public void Interpret_NoDefaultSource_MissingTarget()
    {
        var context = new PaletteContext(En, default, Usd, EnglishPaletteTexts.Instance);
        Assert.Equal(PaletteErrorKind.MissingTarget, PaletteInterpreter.Interpret("100", context).Error);
    }

    [Fact]
    public void Interpret_TargetOnly_UsesDefaultSource()
    {
        // v1 read the only currency as the source ("100 to eur" = 100 EUR → USD); the new parser reads a target.
        Assert.Equal("100|EUR|GBP", PaletteV1CorpusTests.Read("100 to gbp", En));
    }

    // RequiredCodes.

    [Fact]
    public void RequiredCodes_TermsThenTarget_Distinct()
    {
        PaletteContext context = Context();
        PaletteIntent intent = PaletteInterpreter.Interpret("100 usd + 50 eur + 20 usd in gbp", context);
        Assert.Equal([Usd, Eur, Gbp], PaletteInterpreter.RequiredCodes(intent, context));
    }

    [Fact]
    public void RequiredCodes_DefaultsApplied()
    {
        PaletteContext context = Context();
        Assert.Equal([Eur, Usd], PaletteInterpreter.RequiredCodes(PaletteInterpreter.Interpret("100", context), context));
        Assert.Equal([Usd], PaletteInterpreter.RequiredCodes(PaletteInterpreter.Interpret("100 usd", context), context));
    }

    [Fact]
    public void RequiredCodes_NotAConversion_Empty()
    {
        PaletteContext context = Context();
        Assert.Empty(PaletteInterpreter.RequiredCodes(PaletteInterpreter.Interpret("", context), context));
        Assert.Empty(PaletteInterpreter.RequiredCodes(PaletteInterpreter.Interpret("10/0", context), context));
    }

    // HasExplicitCurrency.

    [Theory]
    [InlineData("100 usd", true)]
    [InlineData("$100", true)]
    [InlineData("100 to eur", true)]
    [InlineData("usdeur", true)]
    [InlineData("100", false)]
    [InlineData("10+5%", false)]
    [InlineData("", false)]
    [InlineData("100 xyz", false)]
    public void HasExplicitCurrency_OnlyWhenTyped(string query, bool expected) =>
        Assert.Equal(expected, PaletteInterpreter.HasExplicitCurrency(PaletteInterpreter.Interpret(query, Context())));

    // PaletteDefaults.TryGetSinglePair.

    [Theory]
    [InlineData("100 usd eur", true, "USD", "EUR")]
    [InlineData("100", true, "EUR", "USD")]
    [InlineData("100 usd + 5 usd in eur", true, "USD", "EUR")]
    [InlineData("100 usd + 50 eur in gbp", false, "", "")]
    [InlineData("", false, "", "")]
    public void TryGetSinglePair_OneSourceCurrency(string query, bool expected, string from, string to)
    {
        PaletteContext context = Context();
        bool single = PaletteDefaults.TryGetSinglePair(PaletteInterpreter.Interpret(query, context), context, out CurrencyCode f, out CurrencyCode t);
        Assert.Equal(expected, single);
        Assert.Equal(from, f.Value);
        Assert.Equal(to, t.Value);
    }
}
