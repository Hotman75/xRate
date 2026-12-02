using xRate.Presentation.Tests.Localization;

namespace xRate.Presentation.Tests.Store;

/// <summary>
/// Fiches Store (PHASE9 §6) : présence des fiches livrées (<see cref="StoreLanguages"/>), forme et limites
/// (<see cref="StoreListingValidator"/>), noms de fichiers. Verts sans aucune fiche livrée.
/// </summary>
[Trait("Store", "true")]
public class StoreListingTests
{
    [Fact]
    public void DeliveredListings_ExistAndAreValid()
    {
        var problems = new List<string>();
        foreach (var (product, tag) in StoreLanguages.AllListings())
        {
            string path = RepoPaths.StoreListing(product.Folder(), tag);
            if (!File.Exists(path))
            {
                problems.Add($"{RepoPaths.Relative(path)} : fiche déclarée livrée mais absente");
                continue;
            }

            var listing = StoreListingParser.ParseFile(path);
            problems.AddRange(StoreListingValidator.Validate(listing, product, tag).Select(p => $"{RepoPaths.Relative(path)} : {p}"));
        }

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void DeliveredListings_SameCaptionScenesAcrossLanguages()
    {
        var problems = new List<string>();
        foreach (var product in StoreProducts.All)
        {
            var scenesByTag = StoreLanguages.Listings(product)
                .Select(tag => (tag, path: RepoPaths.StoreListing(product.Folder(), tag)))
                .Where(x => File.Exists(x.path))
                .Select(x => (x.tag, scenes: CaptionScenes(StoreListingParser.ParseFile(x.path))))
                .ToList();
            if (scenesByTag.Count < 2) continue;

            var reference = scenesByTag[0];
            foreach (var other in scenesByTag.Skip(1).Where(o => o.scenes != reference.scenes))
            {
                problems.Add($"{product.Folder()}/{other.tag} : légendes [{other.scenes}] au lieu de [{reference.scenes}] ({reference.tag})");
            }
        }

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void ListingFiles_HavePlannedLanguageNames()
    {
        var problems = new List<string>();
        foreach (var product in StoreProducts.All)
        {
            string dir = RepoPaths.StoreListingsDir(product.Folder());
            if (!Directory.Exists(dir)) continue;
            foreach (string file in Directory.EnumerateFiles(dir))
            {
                string name = Path.GetFileName(file);
                bool planned = name.EndsWith(".md", StringComparison.Ordinal)
                    && StoreLanguages.Planned.Contains(Path.GetFileNameWithoutExtension(name), StringComparer.Ordinal);
                if (!planned) problems.Add($"{RepoPaths.Relative(file)} : nom attendu <étiquette>.md parmi {string.Join(", ", StoreLanguages.Planned)}");
            }
        }

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void Validator_SampleListing_NoProblem()
    {
        var listing = StoreListingParser.Parse(StoreSampleListing.AppEnglish);

        Assert.Empty(StoreListingValidator.Validate(listing, StoreProduct.App, "en-US"));
    }

    [Theory]
    [InlineData("xRate: Currency Converter", "xRate - Quick Currency Converter", "nom réservé")]
    [InlineData("## Copyright", "## Rights", "sections [")]
    [InlineData("Version 2.0.", "", "« What's new » vide")]
    [InlineData("- currency converter", "- currency converter\n- currency converter", "mot-clé en double")]
    [InlineData("- currency converter", "- a very long keyword that exceeds thirty", "caractères (max 30)")]
    [InlineData("- 01-main: Every currency at a glance", "- 01-main Every currency", "légende mal formée")]
    [InlineData("- 01-main:", "- 11-unknown:", "scène inconnue")]
    [InlineData("- Convert between currencies", "Convert between currencies", "ligne hors liste")]
    [InlineData("A fast currency converter for Windows,", "A fast tool. A currency converter for Windows,", "1re phrase")]
    public void Validator_DetectsProblem(string oldText, string newText, string expected)
    {
        var problems = StoreListingValidator.Validate(StoreSampleListing.With(oldText, newText), StoreProduct.App, "en-US");

        Assert.Contains(problems, p => p.Contains(expected, StringComparison.Ordinal));
    }

    [Fact]
    public void Validator_LengthLimits()
    {
        string longCaption = new('x', StoreListingLimits.CaptionProjectMax + 1);
        string longShort = "A currency converter. " + new string('x', StoreListingLimits.ShortDescriptionProjectMax);
        string tooManyWords = string.Join('\n', Enumerable.Range(0, 7).Select(i => $"- w{i}a w{i}b w{i}c w{i}d"));

        Assert.Contains(Validate("Every currency at a glance", longCaption), p => p.Contains("légende 01-main", StringComparison.Ordinal));
        Assert.Contains(Validate("A fast currency converter for Windows, with daily exchange rates.", longShort),
            p => p.Contains("« Short description »", StringComparison.Ordinal));
        Assert.Contains(Validate("- currency converter\n- exchange rates", tooManyWords), p => p.Contains("mots distincts", StringComparison.Ordinal));

        static IReadOnlyList<string> Validate(string oldText, string newText) =>
            StoreListingValidator.Validate(StoreSampleListing.With(oldText, newText), StoreProduct.App, "en-US");
    }

    [Fact]
    public void Languages_MergeExtra_ByProduct()
    {
        var merged = StoreLanguages.Merge([], StoreProduct.App, " app/fr-FR, ext/en-US ,app/fr-FR");

        Assert.Equal(["fr-FR"], merged);
        Assert.Equal(["en-US"], StoreLanguages.Merge([], StoreProduct.Ext, "app/fr-FR,ext/en-US"));
        Assert.Empty(StoreLanguages.Merge([], StoreProduct.App, null));
    }

    private static string CaptionScenes(StoreListing listing) =>
        string.Join(", ", (listing.Section(StoreListingSections.ScreenshotCaptions)?.Items ?? [])
            .Select(i => StoreListingParser.TryParseCaption(i, out var c) ? c.SceneFile : "?"));
}
