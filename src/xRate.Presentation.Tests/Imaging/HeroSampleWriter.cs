using xRate.Core.History;
using xRate.Presentation.Imaging;

namespace xRate.Presentation.Tests.Imaging;

/// <summary>
/// Dev helper: writes sample hero PNGs (light/dark × rising/falling/flat/single point/banner) to
/// <c>artifacts/hero-samples/</c> at the repository root, for a visual check. Skipped unless the environment variable
/// <c>XRATE_HERO_SAMPLES=1</c> is set.
/// </summary>
public sealed class HeroSampleWriter
{
    private const string Variable = "XRATE_HERO_SAMPLES";

    [Fact]
    public void WriteSamples()
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable(Variable) == "1", $"Set {Variable}=1 to write the hero samples.");

        string folder = Path.Combine(RepositoryRoot(), "artifacts", "hero-samples");
        Directory.CreateDirectory(folder);

        var cases = new (string Name, List<RatePoint> Series)[]
        {
            ("rising", HeroSeries.Rising()),
            ("falling", HeroSeries.Falling()),
            ("flat", HeroSeries.Flat()),
            ("single", [new RatePoint(new DateOnly(2026, 12, 4), 1.0834)]),
            ("banner", []),
        };
        foreach (var theme in new[] { HeroTheme.Light, HeroTheme.Dark })
        {
            string suffix = theme == HeroTheme.Light ? "light" : "dark";
            foreach (var (name, series) in cases)
                File.WriteAllBytes(Path.Combine(folder, $"hero-{name}-{suffix}.png"), PairHeroRenderer.Render(series, theme));
            File.WriteAllBytes(Path.Combine(folder, $"hero-rising-{suffix}-1x.png"),
                PairHeroRenderer.Render(HeroSeries.Rising(), theme, PairHeroRenderer.DefaultWidth / 2, PairHeroRenderer.DefaultHeight / 2));
        }
    }

    private static string RepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "xRate.slnx"))) return dir.FullName;
        throw new InvalidOperationException("xRate.slnx not found above the test output folder.");
    }
}
