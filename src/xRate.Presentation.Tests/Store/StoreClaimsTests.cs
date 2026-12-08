using System.Xml.Linq;
using xRate.Core.Currencies;
using xRate.Core.Helpers;
using xRate.Core.Parsing;
using xRate.Presentation.Palette.Dock;
using xRate.Presentation.Tests.Localization;

namespace xRate.Presentation.Tests.Store;

/// <summary>
/// Claims (CLAIMS.md): forbidden terms per language in the delivered listings, and measures of
/// CLAIMS.md (<see cref="StoreClaimFacts"/>) rechecked against the code. Green without any delivered listing.
/// </summary>
[Trait("Store", "true")]
public class StoreClaimsTests
{
    [Fact]
    public void DeliveredListings_NoForbiddenClaim()
    {
        StoreDocsGuard.RequireStoreDocs();
        var problems = new List<string>();
        foreach (var (product, tag) in StoreLanguages.AllListings())
        {
            string path = RepoPaths.StoreListing(product.Folder(), tag);
            if (!File.Exists(path)) continue; // reported by StoreListingTests
            var listing = StoreListingParser.ParseFile(path);
            problems.AddRange(StoreClaimsChecker.Check(listing, tag).Select(p => $"{RepoPaths.Relative(path)} : {p}"));
        }

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void Checker_SampleListing_NoProblem()
    {
        Assert.Empty(StoreClaimsChecker.Check(StoreListingParser.Parse(StoreSampleListing.AppEnglish), "en-US"));
    }

    [Theory]
    [InlineData("en-US", "Live rates in real time.")]
    [InlineData("en-US", "Over 150+ currencies.")]
    [InlineData("en-US", "All 219 currencies.")]
    [InlineData("en-US", "Your favorites sync across devices.")]
    [InlineData("en-US", "Get instant alerts.")]
    [InlineData("fr-FR", "Des taux en temps réel.")]
    [InlineData("fr-FR", "Des alertes instantanées.")]
    [InlineData("fr-FR", "Synchronisation entre vos PC.")]
    [InlineData("de-DE", "Kurse in Echtzeit.")]
    [InlineData("de-DE", "Kurs von gestern.")]
    [InlineData("es-ES", "Tipos en tiempo real.")]
    [InlineData("es-ES", "Tipo de ayer.")]
    [InlineData("pt-BR", "Cotações em tempo real.")]
    [InlineData("ja-JP", "リアルタイムの為替レート")]
    [InlineData("zh-Hans", "实时汇率")]
    public void Checker_ForbiddenTerm_Detected(string tag, string description)
    {
        var listing = StoreSampleListing.With("Convert more than 150 currencies, precious metals and cryptocurrencies.", description);

        Assert.NotEmpty(StoreClaimsChecker.Check(listing, tag));
    }

    [Theory]
    [InlineData("en-US", "Delivers daily rates. Type 2+2 or 100 usd + 50 gbp.")]
    [InlineData("fr-FR", "Plus de 150 devises, taux quotidiens.")]
    [InlineData("de-DE", "Mehr als 150 Währungen.")]
    public void Checker_AllowedText_NotFlagged(string tag, string description)
    {
        var listing = StoreSampleListing.With("Convert more than 150 currencies, precious metals and cryptocurrencies.", description);

        Assert.Empty(StoreClaimsChecker.Check(listing, tag));
    }

    [Fact]
    public void Checker_WidgetWithoutWindows11_Flagged()
    {
        var without = StoreSampleListing.With("- History chart", "- Widget with your favorites");
        var with = StoreSampleListing.With("- History chart", "- Windows 11 widget with your favorites");

        Assert.Contains(StoreClaimsChecker.Check(without, "en-US"), p => p.Contains("Windows 11", StringComparison.Ordinal));
        Assert.Empty(StoreClaimsChecker.Check(with, "en-US"));
    }

    [Fact]
    public void Facts_CatalogCounts_MatchBuiltInList()
    {
        var kinds = CurrencyMapper.SupportedCurrencies.GroupBy(c => c.Kind).ToDictionary(g => g.Key, g => g.Count());

        Assert.Equal(StoreClaimFacts.BuiltInFiat, kinds[CurrencyKind.Fiat]);
        Assert.Equal(StoreClaimFacts.BuiltInMetals, kinds[CurrencyKind.Metal]);
        Assert.Equal(StoreClaimFacts.BuiltInCryptos, kinds[CurrencyKind.Crypto]);
        Assert.True(StoreClaimFacts.BuiltInFiat > StoreClaimFacts.PublishedFiatFloor);
        Assert.True(CurrencyMapper.SupportedCurrencies.Count > StoreClaimFacts.PublishedTotalFloor);
    }

    [Fact]
    public void Facts_PaletteLimits_MatchCode()
    {
        Assert.Equal(StoreClaimFacts.MaxTargets, ConversionQuery.MaxTargets);
        Assert.Equal(StoreClaimFacts.DockMaxEntries, DockTicker.MaxEntries);
    }

    [Fact]
    public void Facts_ManifestsMinVersion()
    {
        foreach (string manifest in new[] { RepoPaths.AppManifest, RepoPaths.ExtManifest })
        {
            var families = XDocument.Load(manifest).Descendants().Where(e => e.Name.LocalName == "TargetDeviceFamily").ToList();

            Assert.NotEmpty(families);
            Assert.All(families, f => Assert.Equal(StoreClaimFacts.MinVersion, (string?)f.Attribute("MinVersion")));
        }
    }

    [Fact]
    public void Facts_ProjectsPlatforms()
    {
        foreach (string csproj in new[] { RepoPaths.AppCsproj, RepoPaths.ExtCsproj })
        {
            var document = XDocument.Load(csproj);
            string? Value(string name) => document.Descendants().FirstOrDefault(e => e.Name.LocalName == name)?.Value.Trim();

            Assert.Equal(StoreClaimFacts.Platforms, Value("Platforms")?.Split(';'));
            Assert.Equal(StoreClaimFacts.BundlePlatforms, Value("AppxBundlePlatforms"));
        }
    }

    [Fact]
    public void ClaimsDocument_CitesTheFacts()
    {
        StoreDocsGuard.RequireStoreDocs();
        string claims = File.ReadAllText(RepoPaths.StoreClaims);

        Assert.Contains(StoreClaimFacts.BuiltInFiat.ToString(System.Globalization.CultureInfo.InvariantCulture), claims, StringComparison.Ordinal);
        Assert.Contains(StoreClaimFacts.BuiltInCryptos.ToString(System.Globalization.CultureInfo.InvariantCulture), claims, StringComparison.Ordinal);
        Assert.Contains(StoreClaimFacts.MinVersion, claims, StringComparison.Ordinal);
        Assert.Contains("ARM64", claims, StringComparison.Ordinal);
    }
}
