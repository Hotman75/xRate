using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Search;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;
using static xRate.Presentation.Tests.Palette.Results.ResultFixtures;

namespace xRate.Presentation.Tests.Palette.Results;

public class PaletteReadingsTests
{
    [Fact]
    public void PerTarget_OneIntentPerTarget_WithoutExtraTargetsNorOtherReading()
    {
        var targets = PaletteReadings.PerTarget(Interpret("250 eur to usd, gbp, jpy"));

        Assert.Equal(["USD", "GBP", "JPY"], targets.Select(t => t.Query!.Target!.Value.Value));
        Assert.All(targets, t => Assert.Empty(t.Query!.ExtraTargets));
        Assert.All(targets, t => Assert.Null(t.Query!.AlternativeReading));
    }

    [Fact]
    public void PerTarget_SingleTarget_IsTheIntentItself()
    {
        PaletteIntent intent = Interpret("100 eur to usd");

        Assert.Same(intent, Assert.Single(PaletteReadings.PerTarget(intent)));
    }

    [Fact]
    public void Alternative_OnlyForAnAmbiguousNumber()
    {
        Assert.Null(PaletteReadings.Alternative(Interpret("100 usd to eur")));
        PaletteIntent other = PaletteReadings.Alternative(Interpret("1,234 usd to eur"))!;
        Assert.Equal(1.234, Assert.Single(other.Query!.Terms).Amount, 10);
    }

    [Fact]
    public void PairsOf_CoversEveryTargetAndTheOtherReading()
    {
        var pairs = PaletteRateAcquirer.PairsOf(Interpret("250 eur to usd, gbp, jpy"), Context());

        Assert.Equal(["USD", "GBP", "JPY"], pairs.Where(p => p.From == Eur).Select(p => p.To.Value).Distinct());
    }

    [Fact]
    public void TryGetSinglePair_FalseForSeveralTargets()
    {
        Assert.False(PaletteDefaults.TryGetSinglePair(Interpret("250 eur to usd, gbp"), Context(), out _, out _));
        Assert.True(PaletteDefaults.TryGetSinglePair(Interpret("250 eur to usd"), Context(), out var from, out var to));
        Assert.Equal((Eur, Usd), (from, to));
    }
}
