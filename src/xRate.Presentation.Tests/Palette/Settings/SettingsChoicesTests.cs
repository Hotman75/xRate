using xRate.Core.Currencies;
using xRate.Core.Helpers;
using xRate.Presentation.Palette.Settings;
using xRate.Presentation.Tests.Fakes;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette.Settings;

/// <summary>Phase 11 V2 : choix du formulaire Settings depuis le catalogue (noms localisés), valeur courante toujours présente.</summary>
public class SettingsChoicesTests
{
    private static readonly StubCurrencyCatalog Catalog = new(
    [
        StubCurrencyCatalog.Info("USD", "Dollar des États-Unis", CurrencyKind.Fiat, "$") with { EnglishName = "US Dollar" },
        StubCurrencyCatalog.Info("EUR", "Euro", CurrencyKind.Fiat, "€"),
        StubCurrencyCatalog.Info("XAU", "Or", CurrencyKind.Metal) with { EnglishName = "Gold" },
        StubCurrencyCatalog.Info("BTC", "Bitcoin", CurrencyKind.Crypto, "₿"),
        StubCurrencyCatalog.Info("CMD", "Commodity", CurrencyKind.Fiat),
    ]);

    [Fact]
    public void Build_FromCatalog_SortedByCode_LocalizedNames_V1Emoji()
    {
        IReadOnlyList<SettingsChoice> choices = SettingsChoices.Build(Catalog, Eur, Usd);

        Assert.Equal(["BTC", "CMD", "EUR", "USD", "XAU"], choices.Select(c => c.Value));
        Assert.Equal("USD - Dollar des États-Unis", choices.Single(c => c.Value == "USD").Title);
        Assert.Equal("EUR - Euro", choices.Single(c => c.Value == "EUR").Title);
        Assert.Equal("🥇 XAU - Or", choices.Single(c => c.Value == "XAU").Title);
        Assert.Equal("₿ BTC - Bitcoin", choices.Single(c => c.Value == "BTC").Title);
    }

    [Fact]
    public void Build_CatalogCodeOutsideStaticList_Offered()
    {
        Assert.False(CurrencyMapper.IsKnownCode("CMD"));
        Assert.Contains(SettingsChoices.Build(Catalog, Eur, Usd), c => c.Value == "CMD" && c.Title == "CMD - Commodity");
    }

    [Fact]
    public void Build_CurrentValueOutsideCatalog_AppendedOnce()
    {
        IReadOnlyList<SettingsChoice> choices = SettingsChoices.Build(Catalog, Gbp, Gbp);

        SettingsChoice gbp = Assert.Single(choices, c => c.Value == "GBP");
        Assert.Same(gbp, choices[^1]);
        Assert.Equal("GBP - British Pound", gbp.Title);
    }

    [Fact]
    public void Build_UnknownCurrentValue_CodeAlone()
    {
        IReadOnlyList<SettingsChoice> choices = SettingsChoices.Build(Catalog, CurrencyCode.Parse("ZZZZ"), Usd);
        Assert.Equal("ZZZZ", choices[^1].Title);
        Assert.Single(choices, c => c.Value == "USD");
    }

    [Fact]
    public void Build_EmptyCurrentIgnored()
    {
        Assert.Equal(5, SettingsChoices.Build(Catalog, default, default).Count);
    }

    [Fact]
    public void Build_NoCatalog_BuiltInV1List()
    {
        IReadOnlyList<SettingsChoice> choices = SettingsChoices.Build(null, Eur, Usd);

        Assert.Equal(CurrencyMapper.SupportedCurrencies.Count, choices.Count);
        Assert.Contains(choices, c => c.Value == "EUR" && c.Title.StartsWith("EUR - ", StringComparison.Ordinal));
        Assert.Equal(choices.Select(c => c.Value).Order(StringComparer.Ordinal), choices.Select(c => c.Value));
    }

    [Fact]
    public void Build_EmptyCatalog_BuiltInV1List()
    {
        Assert.Equal(CurrencyMapper.SupportedCurrencies.Count, SettingsChoices.Build(new StubCurrencyCatalog([]), Eur, Usd).Count);
    }

    [Fact]
    public void Build_DuplicateCatalogEntries_Once()
    {
        var catalog = new StubCurrencyCatalog([StubCurrencyCatalog.Info("EUR", "Euro"), StubCurrencyCatalog.Info("EUR", "Euro bis")]);
        Assert.Single(SettingsChoices.Build(catalog, Eur, Eur));
    }

    [Fact]
    public void Contains_ByCode()
    {
        IReadOnlyList<SettingsChoice> choices = SettingsChoices.Build(Catalog, Eur, Usd);
        Assert.True(SettingsChoices.Contains(choices, Usd));
        Assert.False(SettingsChoices.Contains(choices, Jpy));
    }
}
