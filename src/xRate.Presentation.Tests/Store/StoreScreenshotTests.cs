using System.Text.RegularExpressions;
using xRate.Presentation.Tests.Localization;

namespace xRate.Presentation.Tests.Store;

/// <summary>
/// Planches Store (PHASE9 §2.2, §6) : format de tout PNG présent sous <c>docs/store/screenshots/{app,ext}/&lt;tag&gt;</c>
/// (nom <c>NN-scene.png</c> d'une scène connue, PNG valide, dimensions et poids), complétude des séries livrées
/// (<see cref="StoreLanguages.Screenshots"/> : 1 à 10, scènes obligatoires). Les dossiers <c>_manual</c> et <c>_raw</c>
/// (sous <c>docs/store/screenshots</c>) ne sont pas contrôlés. Verts sans aucune capture.
/// </summary>
[Trait("Store", "true")]
public partial class StoreScreenshotTests
{
    [GeneratedRegex(@"^(?<number>\d{2})-(?<scene>[a-z0-9]+(-[a-z0-9]+)*)\.png$")]
    private static partial Regex FileNamePattern();

    [Fact]
    public void ExistingScreenshots_ValidNamesAndFormat()
    {
        var problems = new List<string>();
        foreach (var product in StoreProducts.All)
        {
            string root = RepoPaths.StoreScreenshotsDir(product.Folder());
            if (!Directory.Exists(root)) continue;

            foreach (string dir in Directory.EnumerateDirectories(root))
            {
                string tag = Path.GetFileName(dir);
                if (!StoreLanguages.Planned.Contains(tag, StringComparer.Ordinal))
                {
                    problems.Add($"{RepoPaths.Relative(dir)} : dossier attendu parmi {string.Join(", ", StoreLanguages.Planned)}");
                    continue;
                }

                foreach (string file in Directory.EnumerateFiles(dir))
                {
                    problems.AddRange(CheckFile(file, product).Select(p => $"{RepoPaths.Relative(file)} : {p}"));
                }
            }

            foreach (string stray in Directory.EnumerateFiles(root))
            {
                problems.Add($"{RepoPaths.Relative(stray)} : fichier hors dossier de langue");
            }
        }

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void DeliveredScreenshots_CountAndRequiredScenes()
    {
        var problems = new List<string>();
        foreach (var (product, tag) in StoreLanguages.AllScreenshots())
        {
            string dir = RepoPaths.StoreScreenshots(product.Folder(), tag);
            var names = Directory.Exists(dir)
                ? Directory.EnumerateFiles(dir, "*.png").Select(Path.GetFileName).OfType<string>().ToHashSet(StringComparer.Ordinal)
                : [];

            if (names.Count is < StoreListingLimits.ScreenshotCountMin or > StoreListingLimits.ScreenshotCountMax)
            {
                problems.Add($"{RepoPaths.Relative(dir)} : {names.Count} captures (attendu {StoreListingLimits.ScreenshotCountMin} à {StoreListingLimits.ScreenshotCountMax})");
            }

            foreach (var scene in StoreScenes.Of(product).Where(s => s.Required && !names.Contains(s.FileName)))
            {
                problems.Add($"{RepoPaths.Relative(dir)} : scène obligatoire {scene.FileName} absente");
            }
        }

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void PngHeader_ReadsDimensions()
    {
        byte[] header =
        [
            0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R',
            0, 0, 0x09, 0x60, 0, 0, 0x05, 0x46,
        ];

        Assert.True(PngHeader.TryRead(header, out int width, out int height));
        Assert.Equal((2400, 1350), (width, height));

        header[1] = 0;
        Assert.False(PngHeader.TryRead(header, out _, out _));
        Assert.False(PngHeader.TryRead(header.AsSpan(0, 10), out _, out _));
    }

    [Fact]
    public void PngHeader_ReadsARealAsset()
    {
        string icon = Path.Combine(RepoPaths.AppProject, "Assets", "Widget", "Rates_Icon.png");

        Assert.True(PngHeader.TryRead(icon, out int width, out int height));
        Assert.True(width > 0 && height > 0);
    }

    [Theory]
    [InlineData("01-main.png", true)]
    [InlineData("06-fees-date.png", true)]
    [InlineData("1-main.png", false)]
    [InlineData("01-Main.png", false)]
    [InlineData("01-main.PNG", false)]
    [InlineData("01_main.png", false)]
    public void FileName_Pattern(string name, bool valid)
    {
        Assert.Equal(valid, FileNamePattern().IsMatch(name));
    }

    [Fact]
    public void Scenes_NumbersAndIdsUnique()
    {
        foreach (var product in StoreProducts.All)
        {
            var scenes = StoreScenes.Of(product);
            Assert.Equal(scenes.Count, scenes.Select(s => s.Number).Distinct().Count());
            Assert.Equal(scenes.Count, scenes.Select(s => s.Id).Distinct().Count());
            // Catalogue de scènes (11 en app) : la limite Store (10 captures livrées) vaut pour les scènes obligatoires
            // et pour chaque dossier livré (Screenshots_*), pas pour le catalogue.
            Assert.True(scenes.Count(s => s.Required) <= StoreListingLimits.ScreenshotCountMax);
            Assert.All(scenes, s => Assert.Matches(FileNamePattern(), s.FileName));
        }
    }

    private static IEnumerable<string> CheckFile(string file, StoreProduct product)
    {
        string name = Path.GetFileName(file);
        var match = FileNamePattern().Match(name);
        if (!match.Success)
        {
            yield return "nom attendu NN-scene.png (minuscules)";
            yield break;
        }

        var scene = StoreScenes.Of(product).FirstOrDefault(s => s.FileName == name);
        if (scene is null) yield return $"scène inconnue pour {product.Folder()} (voir StoreScenes)";

        long size = new FileInfo(file).Length;
        if (size > StoreListingLimits.ScreenshotMaxBytes) yield return $"{size} octets (max {StoreListingLimits.ScreenshotMaxBytes})";

        if (!PngHeader.TryRead(file, out int width, out int height))
        {
            yield return "en-tête PNG invalide";
            yield break;
        }

        if (width is < StoreListingLimits.ScreenshotMinWidth or > StoreListingLimits.ScreenshotMaxWidth
            || height is < StoreListingLimits.ScreenshotMinHeight or > StoreListingLimits.ScreenshotMaxHeight)
        {
            yield return $"{width}×{height} hors de {StoreListingLimits.ScreenshotMinWidth}×{StoreListingLimits.ScreenshotMinHeight} à {StoreListingLimits.ScreenshotMaxWidth}×{StoreListingLimits.ScreenshotMaxHeight}";
        }
    }
}
