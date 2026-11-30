using xRate.Core.Rates;
using static xRate.Core.Tests.Rates.RateTestHelpers;

namespace xRate.Core.Tests.Rates;

/// <summary>Lecture des réponses fawazahmed0 (clés en minuscules, racine dynamique).</summary>
public class FawazResponseParserTests
{
    [Fact]
    public void Parse_RealResponse_UppercasesCodesAndReadsDate()
    {
        var parsed = FawazResponseParser.Parse(Fixture("fawaz-eur-latest.json"), Code("EUR"), null);

        Assert.NotNull(parsed);
        var (rates, date) = parsed.Value;
        Assert.Equal(new DateOnly(2026, 11, 29), date);
        Assert.Equal(1.09479927, rates["USD"]);
        Assert.Equal(0.00029957485, rates["XAU"]);
        Assert.Equal(1.09604546, rates["USDT"]);
        Assert.Equal(1.0, rates["EUR"]);
        Assert.All(rates.Keys, k => Assert.Equal(k.ToUpperInvariant(), k));
    }

    [Fact]
    public void Parse_DropsCodesUnknownToTheApp()
    {
        var (rates, _) = FawazResponseParser.Parse(Fixture("fawaz-eur-latest.json"), Code("EUR"), null)!.Value;

        Assert.False(rates.ContainsKey("1INCH")); // pas un code valide (chiffre)
        Assert.False(rates.ContainsKey("EURC"));  // inconnu de l'app
    }

    [Fact]
    public void Parse_WithQuotes_KeepsOnlyThem()
    {
        var (rates, _) = FawazResponseParser.Parse(Fixture("fawaz-eur-latest.json"), Code("EUR"), [Code("USD"), Code("GBP")])!.Value;

        Assert.Equal(["GBP", "USD"], rates.Keys.Order());
    }

    [Fact]
    public void Parse_OtherBase_ReadsItsLowercaseRootKey()
    {
        const string json = """{ "date": "2026-11-29", "usd": { "eur": 0.91, "jpy": 159.4 } }""";

        var (rates, _) = FawazResponseParser.Parse(json, Code("USD"), null)!.Value;

        Assert.Equal(0.91, rates["EUR"]);
        Assert.Equal(159.4, rates["jpy"]); // dictionnaire insensible à la casse
    }

    [Theory]
    [InlineData("""{ "date": "2026-11-29", "usd": { "eur": 0.91 } }""")] // racine d'une autre base
    [InlineData("""{ "date": "2026-11-29", "eur": [1, 2] }""")]
    [InlineData("[]")]
    [InlineData("not json")]
    [InlineData("Could not find the requested file /v1/currencies/eur.min.json")]
    public void Parse_UnusableBody_ReturnsNull(string json)
    {
        Assert.Null(FawazResponseParser.Parse(json, Code("EUR"), null));
    }

    [Fact]
    public void Parse_SkipsInvalidRatesAndKeepsMissingDateNull()
    {
        const string json = """{ "eur": { "usd": -1, "gbp": 0, "jpy": "174", "chf": 0.915, "cad": null } }""";

        var (rates, date) = FawazResponseParser.Parse(json, Code("EUR"), null)!.Value;

        Assert.Null(date);
        Assert.Equal(["CHF"], rates.Keys);
    }
}
