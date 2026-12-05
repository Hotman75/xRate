using xRate.Core.Currencies;
using xRate.Presentation.Palette;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette;

/// <summary>Candidates of an ambiguous currency ("Did you mean ...?").</summary>
public class PaletteAmbiguityCandidatesTests
{
    [Theory]
    [InlineData("peso", "MXN, ARS, CLP, COP, PHP, UYU")]
    [InlineData("Pesos", "MXN, ARS, CLP, COP, PHP, UYU")]
    [InlineData("francs", "CHF, XOF, XAF, XPF")]
    [InlineData("dirham", "AED, MAD")]
    [InlineData("riyals", "SAR, QAR")]
    [InlineData("ARGENT", "XAG")]
    [InlineData("couronnes", "SEK, NOK, DKK, CZK, ISK")]
    public void For_AmbiguousWord(string word, string expected) =>
        Assert.Equal(expected, PaletteAmbiguityCandidates.Join(PaletteAmbiguityCandidates.For(word)));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("dollar")]
    [InlineData("xyz")]
    public void For_NotAmbiguous_Empty(string? word) => Assert.Empty(PaletteAmbiguityCandidates.For(word));

    [Fact]
    public void EveryAmbiguousWordOfCore_HasCandidates()
    {
        string[] words = ["argent", "franc", "peso", "dirham", "dinar", "couronne", "krone", "krona", "crown", "rial", "riyal"];
        Assert.All(words, w =>
        {
            Assert.True(CurrencyAliases.IsAmbiguous(w), w);
            Assert.NotEmpty(PaletteAmbiguityCandidates.For(w));
        });
    }

    [Theory]
    [InlineData("plata", "XAG")]
    [InlineData("francos", "CHF, XOF, XAF, XPF")]
    [InlineData("coronas", "SEK, NOK, DKK, CZK, ISK")]
    [InlineData("coroa", "SEK, NOK, DKK, CZK, ISK")]
    [InlineData("Kronen", "SEK, NOK, DKK, CZK, ISK")]
    [InlineData("ペソ", "MXN, ARS, CLP, COP, PHP, UYU")]
    [InlineData("フラン", "CHF, XOF, XAF, XPF")]
    [InlineData("ディナール", "KWD, BHD, JOD, TND, DZD, RSD")]
    [InlineData("比索", "MXN, ARS, CLP, COP, PHP, UYU")]
    [InlineData("克朗", "SEK, NOK, DKK, CZK, ISK")]
    public void For_AmbiguousWordInOtherLanguages(string word, string expected) =>
        Assert.Equal(expected, PaletteAmbiguityCandidates.Join(PaletteAmbiguityCandidates.For(word)));

    [Fact]
    public void Interpret_Ambiguous_CarriesCandidates()
    {
        PaletteIntent intent = PaletteInterpreter.Interpret("5 pesos", Context());

        Assert.Equal(PaletteErrorKind.AmbiguousCurrency, intent.Error);
        Assert.Equal("pesos", intent.ErrorDetail);
        Assert.Equal(CurrencyCode.Parse("MXN"), intent.Candidates[0]);
    }

    [Theory]
    [InlineData("100 xyz")]
    [InlineData("10/0 usd")]
    [InlineData("100 usd to eur")]
    public void Interpret_OtherIntents_NoCandidates(string query) =>
        Assert.Empty(PaletteInterpreter.Interpret(query, Context()).Candidates);

    [Fact]
    public void ErrorRow_AmbiguousWithCandidates_DidYouMeanSubtitle()
    {
        PaletteIntent intent = PaletteInterpreter.Interpret("5 pesos", Context());

        PaletteRow row = Assert.Single(ConversionRowComposer.Error(intent, Context()));

        Assert.Equal(PaletteRowKind.Error, row.Kind);
        Assert.Equal("“pesos” is ambiguous — use a currency code", row.Title);
        Assert.Equal("Did you mean MXN, ARS, CLP, COP, PHP, UYU?", row.Subtitle);
    }

    [Fact]
    public void ErrorRow_OtherError_SameAsKindOverload()
    {
        PaletteIntent intent = PaletteInterpreter.Interpret("100 xyz", Context());

        PaletteRow byIntent = Assert.Single(ConversionRowComposer.Error(intent, Context()));
        PaletteRow byKind = Assert.Single(ConversionRowComposer.Error(intent.Error!.Value, intent.ErrorDetail, Context()));

        Assert.Equal((byKind.Title, byKind.Subtitle), (byIntent.Title, byIntent.Subtitle));
    }

    [Fact]
    public void FavoritesPage_AmbiguousError_ShowsCandidates()
    {
        PaletteIntent intent = PaletteInterpreter.Interpret("5 pesos", Context());

        PaletteRow row = Assert.Single(FavoritesRowComposer.Build(intent, Favorites("USD"), Context(), Rates));

        Assert.StartsWith("Did you mean MXN", row.Subtitle, StringComparison.Ordinal);
    }
}
