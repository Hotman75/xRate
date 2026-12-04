using System.Globalization;
using xRate.Core.Helpers;
using xRate.Core.Parsing;
using xRate.Presentation.Palette;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette;

/// <summary>
/// T6 corpus: every query of docs/v2/captures/phase7/baseline-v1.txt (and the N3 / N6 queries) gives the same
/// triplet (amount, from, to) or the same error as v1, in en-US and fr-FR (v1 read numbers culture-independently).
/// Deliberate differences (§2 of PHASE7.md) are listed in <see cref="Deviations"/> and tested on their own.
/// </summary>
public class PaletteV1CorpusTests
{
    /// <summary>Queries whose v2 reading differs from v1 on purpose (see the tests of each one below).</summary>
    private static readonly HashSet<string> Deviations = new(StringComparer.Ordinal)
    {
        "50 € en yens",                   // v1: 50 EUR → USD ("yens" ignored); v2: JPY (§2)
        "100 xyz",                        // v1: 100 EUR → USD; v2: Unknown currency (§2)
        "abc",                            // v1: home rows; v2: Unknown currency (same rule as "100 xyz")
        "100 usd + 50 eur in gbp",        // v1: 150 USD → EUR; v2: total + one row per term (§2)
        "100 usd to eur on 2024-03-01",   // v1: 1002020 USD → EUR; v2: error (7b witness, §2)
        "10/0",                           // v1: "Amount too high"; v2: "Can't divide by zero"
        "1e3 usd",                        // v1: 13 "E" → USD (invalid code "E"); v2: Unknown currency "e"
        "100 to gbp",                     // v1: 100 GBP → USD (only currency = source); v2: 100 EUR → GBP (target)
    };

    /// <summary>Expected v1 triplets, copied from baseline-v1.txt (defaults EUR → USD).</summary>
    public static TheoryData<string, string> Baseline => new()
    {
        { "100 USD EUR", "100|USD|EUR" },
        { "100 usd eur", "100|USD|EUR" },
        { "100 usd to eur", "100|USD|EUR" },
        { "100 usd", "100|USD|USD" },
        { "100", "100|EUR|USD" },
        { "usd", "1|USD|USD" },
        { "$100", "100|USD|USD" },
        { "usdeur", "1|USD|EUR" },
        { "usdtry", "1|USD|TRY" },
        { "10+5%", "10.5|EUR|USD" },
        { "10+5% usd to eur", "10.5|USD|EUR" },
        { "2*(3+4) eur", "14|EUR|USD" },
        { "9999999999999", "error:AmountTooHigh" },
        { "1000000000000 usd eur", "1000000000000|USD|EUR" },
        { "1 btc", "1|BTC|USD" },
        { "20 usdt eur", "20|USDT|EUR" },
        { "1 xau", "1|XAU|USD" },
        { "1,5 usd", "1.5|USD|USD" },
        { "1.5 usd", "1.5|USD|USD" },
        { "-5 usd", "-5|USD|USD" },
        { "", "home" },
    };

    [Theory]
    [MemberData(nameof(Baseline))]
    public void Baseline_EnUs_SameAsV1(string query, string expected) =>
        Assert.Equal(expected, Read(query, En));

    [Theory]
    [MemberData(nameof(Baseline))]
    public void Baseline_FrFr_SameAsV1(string query, string expected) =>
        Assert.Equal(expected, Read(query, Fr));

    /// <summary>Corpus compared with the real v1 code (InputParser + v1 defaults), deviations excluded.</summary>
    public static TheoryData<string> LiveCorpus => new(
        "100 USD EUR", "100 usd eur", "100 usd to eur", "100 usd", "100", "usd", "$100", "usdeur", "usdtry",
        "10+5%", "10+5% usd to eur", "2*(3+4) eur", "9999999999999", "1000000000000 usd eur", "1 btc", "20 usdt eur",
        "1 xau", "1,5 usd", "1.5 usd", "-5 usd", "€50", "50 €", "£20 usd", "100 gbp jpy", "usd eur", "eur",
        "100 usd eur gbp", "usd eur 100", "1000000000001 usd eur", "100 usd to", "0.5 btc eur", "100 EUR USD",
        "200 chf", "3*4", "(10+5)*2 usd eur");

    [Theory]
    [MemberData(nameof(LiveCorpus))]
    public void LiveCorpus_EnUs_SameAsInputParser(string query) => Assert.Equal(ReadV1(query), Read(query, En));

    [Theory]
    [MemberData(nameof(LiveCorpus))]
    public void LiveCorpus_FrFr_SameAsInputParser(string query) => Assert.Equal(ReadV1(query), Read(query, Fr));

    [Fact]
    public void Deviations_AreReallyDifferentFromV1()
    {
        foreach (string query in Deviations) Assert.NotEqual(ReadV1(query), Read(query, En));
    }

    // Deliberate deviations, one by one.

    [Theory]
    [InlineData("en-US")]
    [InlineData("fr-FR")]
    public void Deviation_FrenchNameOfTarget_ConvertsToJpy(string culture) =>
        Assert.Equal("50|EUR|JPY", Read("50 € en yens", CultureInfo.GetCultureInfo(culture)));

    [Fact]
    public void Deviation_UnknownWord_IsReported()
    {
        PaletteIntent intent = PaletteInterpreter.Interpret("100 xyz", Context());
        Assert.Equal(PaletteErrorKind.UnknownCurrency, intent.Error);
        Assert.Equal("xyz", intent.ErrorDetail);
        Assert.Equal(PaletteErrorKind.UnknownCurrency, PaletteInterpreter.Interpret("abc", Context()).Error);
    }

    [Fact]
    public void Deviation_MixedCurrencies_KeepEveryTerm()
    {
        PaletteIntent intent = PaletteInterpreter.Interpret("100 usd + 50 eur in gbp", Context());
        Assert.Equal(PaletteIntentKind.Convert, intent.Kind);
        Assert.False(intent.FromLegacyParser);
        Assert.Equal(Gbp, intent.Query!.Target);
        Assert.Equal([(100.0, (xRate.Core.Currencies.CurrencyCode?)Usd), (50.0, Eur)], intent.Query.Terms.Select(t => (t.Amount, t.Currency)));
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("fr-FR")]
    public void Deviation_DatedQuery_IsADatedConversion(string culture)
    {
        // Phase 7b (historical rates): the former witness test is inverted, a dated query converts "as of" the date.
        PaletteIntent intent = PaletteInterpreter.Interpret("100 usd to eur on 2024-03-01", Context(CultureInfo.GetCultureInfo(culture)));
        Assert.Equal(PaletteIntentKind.Convert, intent.Kind);
        Assert.Equal(new DateOnly(2024, 3, 1), intent.Query!.AsOf);
        Assert.Equal(100, intent.Query.Terms[0].Amount);
        Assert.Equal(Usd, intent.Query.Terms[0].Currency);
        Assert.Equal(Eur, intent.Query.Target);
    }

    [Fact]
    public void Deviation_LetterGluedToNumber_IsUnknownCurrency()
    {
        // v1 read "1e3 usd" as 13 in the invalid currency "E" (no rate could ever be found).
        PaletteIntent intent = PaletteInterpreter.Interpret("1e3 usd", Context());
        Assert.Equal(PaletteErrorKind.UnknownCurrency, intent.Error);
    }

    [Fact]
    public void Deviation_DivisionByZero_HasItsOwnError() =>
        Assert.Equal("error:DivisionByZero", Read("10/0", En));

    /// <summary>"amount|FROM|TO" (single term, defaults applied), "error:Kind", "home" or "terms:n".</summary>
    internal static string Read(string query, CultureInfo culture)
    {
        PaletteContext context = Context(culture);
        PaletteIntent intent = PaletteInterpreter.Interpret(query, context);
        return intent.Kind switch
        {
            PaletteIntentKind.Empty => "home",
            PaletteIntentKind.Error => $"error:{intent.Error}",
            _ when intent.Query!.Terms.Count != 1 => $"terms:{intent.Query.Terms.Count}",
            _ => Triplet(
                intent.Query.Terms[0].Amount,
                PaletteDefaults.SourceOf(intent.Query.Terms[0], context).Value,
                PaletteDefaults.TargetOf(intent.Query, context).Value),
        };
    }

    /// <summary>Same format, from the v1 code path of xRateExtPage.UpdateSearchText.</summary>
    internal static string ReadV1(string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return "home";
        ParseResult status = InputParser.TryParse(query, out double amount, out string from, out string to);
        return status switch
        {
            ParseResult.InvalidAmount => "error:AmountTooHigh",
            ParseResult.Success or ParseResult.AmountOnly or ParseResult.CurrencyOnly => Triplet(
                amount,
                string.IsNullOrEmpty(from) ? "EUR" : CurrencyMapper.Normalize(from),
                string.IsNullOrWhiteSpace(to) ? "USD" : CurrencyMapper.Normalize(to)),
            _ => "home",
        };
    }

    private static string Triplet(double amount, string from, string to) =>
        $"{amount.ToString("R", CultureInfo.InvariantCulture)}|{from}|{to}";
}
