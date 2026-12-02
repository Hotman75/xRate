using xRate.Core.Currencies;
using xRate.Presentation.Localization;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;
using xRate.Presentation.Text.Resources;
using xRate.Presentation.Tests.Text.Resources;
using xRate.Presentation.ViewModels;
using static xRate.Presentation.Tests.Fakes.StubCurrencyCatalog;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>Sélecteur sur le catalogue aux noms localisés (PHASE8 T10) : nom localisé et nom anglais cherchables.</summary>
public class CurrencyPickerLocalizedSearchTests
{
    private readonly StubCurrencyCatalog _inner = new(
    [
        Info("BTC", "Bitcoin", CurrencyKind.Crypto, "₿"),
        Info("CHF", "Swiss Franc", symbol: "CHF"),
        Info("EUR", "Euro", symbol: "€"),
        Info("JPY", "Japanese Yen", symbol: "¥"),
        Info("USD", "United States Dollar", symbol: "$"),
        Info("XAU", "Gold", CurrencyKind.Metal),
    ]);

    private static string[] Codes(CurrencyPickerViewModel vm) => vm.Results.Select(c => c.Code.Value).ToArray();

    private CurrencyPickerViewModel French() =>
        new(new LocalizedCurrencyCatalog(_inner, "fr-FR", new IcuCurrencyNameLocalizer()));

    [Fact]
    public void LocalizedName_Shown_AndSearchable()
    {
        var vm = French();
        Assert.Equal("Yen japonais", vm.Results.Single(c => c.Code.Value == "JPY").Name);

        vm.SearchText = "japonais";
        Assert.Equal(["JPY"], Codes(vm));

        vm.SearchText = "etats-unis";   // accents ignored
        Assert.Equal(["USD"], Codes(vm));
    }

    [Theory]
    [InlineData("japanese", "JPY")]
    [InlineData("Swiss", "CHF")]
    [InlineData("united states", "USD")]
    [InlineData("gold", "XAU")]
    public void EnglishName_StillSearchable(string query, string expected)
    {
        var vm = French();

        vm.SearchText = query;

        Assert.Equal([expected], Codes(vm));
    }

    [Fact]
    public void Crypto_EnglishNameFromCatalog()
    {
        var vm = French();

        vm.SearchText = "bitcoin";

        var btc = Assert.Single(vm.Results);
        Assert.Equal("Bitcoin", btc.Name);
    }

    [Fact]
    public void Japanese_NamesAndEnglishSearch()
    {
        var vm = new CurrencyPickerViewModel(new LocalizedCurrencyCatalog(_inner, "ja-JP", new IcuCurrencyNameLocalizer()));

        vm.SearchText = "日本";
        Assert.Equal(["JPY"], Codes(vm));

        vm.SearchText = "yen";
        Assert.Equal(["JPY"], Codes(vm));
    }

    [Fact]
    public void BestRankOfBothNames()
    {
        // "or" starts the French name of XAU ("Or"); its English name "Gold" does not match: still found, first.
        var vm = French();

        vm.SearchText = "or";

        Assert.Equal("XAU", vm.Results[0].Code.Value);
    }

    [Fact]
    public void TextsLanguage_FollowsTexts()
    {
        Assert.Equal("en-US", TextsLanguage.Of(EnglishAppTexts.Instance));
        var french = new ResourceAppTexts(new ReswStringSource(new Dictionary<string, string>(), "fr-FR"));
        Assert.Equal("fr-FR", TextsLanguage.Of(french));

        var catalog = TextsLanguage.LocalizeCatalog(_inner, EnglishAppTexts.Instance, new IcuCurrencyNameLocalizer());
        Assert.True(catalog.TryGet("JPY", out var jpy));
        Assert.Equal("Japanese Yen", jpy.Name);
        Assert.Same(catalog, TextsLanguage.LocalizeCatalog(catalog, EnglishAppTexts.Instance));

        var localized = TextsLanguage.LocalizeCatalog(_inner, french, new IcuCurrencyNameLocalizer());
        Assert.True(localized.TryGet("JPY", out jpy));
        Assert.Equal("Yen japonais", jpy.Name);
    }
}
