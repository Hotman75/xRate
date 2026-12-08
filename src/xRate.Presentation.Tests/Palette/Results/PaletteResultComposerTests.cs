using xRate.Core.Parsing;
using xRate.Core.Rates.Adjustments;
using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Search;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;
using static xRate.Presentation.Tests.Palette.Results.ResultFixtures;

namespace xRate.Presentation.Tests.Palette.Results;

public class PaletteResultComposerTests
{
    private static readonly PaletteFavoritesState NoFavorites = new(false, default, [], 0);

    private static PaletteResult Compose(string text, RateAdjustment? adjustment = null, bool withPairActions = false)
    {
        PaletteIntent intent = Interpret(text);
        return PaletteResultComposer.Compose(intent, Context(), Live(intent), adjustment, NoFavorites, withPairActions);
    }

    [Fact]
    public void SingleTarget_RowsMatchTheV1Composer_InConversionsSection_WithDetails()
    {
        PaletteIntent intent = Interpret("100 eur to usd");
        var rates = Live(intent);
        PaletteComputation computation = PaletteCalculator.Compute(intent, Context(), rates.Lookup);
        IReadOnlyList<PaletteRow> v1 = ConversionRowComposer.Result(intent, computation, Context(), NoFavorites, []);

        PaletteResult result = PaletteResultComposer.Compose(intent, Context(), rates, null, NoFavorites, withPairActions: false);

        Assert.Equal(v1.Select(r => (r.Kind, r.Title, r.Subtitle)), result.Rows.Select(r => (r.Kind, r.Title, r.Subtitle)));
        Assert.All(result.Rows, r => Assert.Equal("Conversions", r.Section));
        PaletteRow first = Assert.Single(result.TargetRows);
        Assert.Same(result.Rows[0], first);
        Assert.NotNull(first.Details);
        Assert.Equal(Eur, first.Details!.From);
        Assert.Equal(Usd, first.Details.To);
        Assert.Equal(100, first.Details.Amount);
    }

    [Fact]
    public void SeveralTargets_OneRowPerTarget_RateAsSubtitle_SyncOnFirstOnly()
    {
        PaletteResult result = Compose("250 eur to usd, gbp, jpy");

        Assert.Equal(QueryEvaluationStatus.Success, result.Computation.Status);
        Assert.Equal(3, result.TargetRows.Count);
        Assert.Equal(["USD", "GBP", "JPY"], result.TargetRows.Select(r => r.Icon!.Value.Value));
        Assert.All(result.TargetRows, r => Assert.Equal(PaletteRowKind.Result, r.Kind));
        Assert.All(result.TargetRows, r => Assert.Equal("Conversions", r.Section));
        Assert.StartsWith("1 EUR = ", result.TargetRows[1].Subtitle, StringComparison.Ordinal);
        Assert.EndsWith("GBP", result.TargetRows[1].Subtitle, StringComparison.Ordinal);
        Assert.Equal([true, false, false], result.TargetRows.Select(r => r.WithSyncInfo));
        Assert.All(result.TargetRows, r => Assert.NotNull(r.Details));
        Assert.Equal(Jpy, result.TargetRows[2].Details!.To);
    }

    [Fact]
    public void AmbiguousNumber_AddsTheOtherReadingRow()
    {
        PaletteResult result = Compose("1,234 usd to eur");

        PaletteRow other = result.Rows[^1];
        Assert.Equal("Other reading", other.Section);
        Assert.StartsWith("Other reading: ", other.Subtitle, StringComparison.Ordinal);
        Assert.Contains("USD", other.Subtitle, StringComparison.Ordinal);
        Assert.False(other.WithSyncInfo);
        Assert.Equal(1.234, other.Details!.Amount, 10);
        Assert.DoesNotContain(result.TargetRows, r => ReferenceEquals(r, other));
    }

    [Fact]
    public void UnambiguousNumber_HasNoOtherReadingRow()
    {
        PaletteResult result = Compose("100 usd to eur");

        Assert.DoesNotContain(result.Rows, r => r.Section == "Other reading");
    }

    [Fact]
    public void CorrectedWord_WarningTagOnTheFirstRow_WithDidYouMeanTooltip()
    {
        PaletteResult result = Compose("100 uds to eur");

        PaletteTag tag = Assert.Single(result.Rows[0].Tags, t => t.Tone == PaletteTagTone.Warning);
        Assert.Equal("uds → USD", tag.Text);
        Assert.Equal("Did you mean USD?", tag.ToolTip);
        Assert.Same(result.Rows[0], result.TargetRows[0]);
    }

    [Fact]
    public void Fee_SeedCarriesTheMarketRateAndThePercent()
    {
        PaletteResult result = Compose("100 eur to usd", new RateAdjustment(2, []));

        var seed = result.Rows[0].Details!;
        Assert.Equal(2, seed.FeePercent);
        Assert.Equal(Rate("EUR", "USD")!.Value, seed.MarketRate!.Value, 10);
        Assert.Equal(Rate("EUR", "USD")!.Value * 0.98, seed.Rate, 10);
    }

    [Fact]
    public void Failure_NoSectionNoDetails()
    {
        PaletteIntent intent = Interpret("100 eur to usd");
        PaletteResult result = PaletteResultComposer.Compose(intent, Context(), PaletteRateSet.Empty, null, NoFavorites, false);

        Assert.NotEqual(QueryEvaluationStatus.Success, result.Computation.Status);
        Assert.All(result.Rows, r => Assert.Null(r.Details));
        Assert.Empty(result.TargetRows);
        Assert.Equal([null], result.TargetSlots);
    }

    [Fact]
    public void SeveralTargets_SlotsMatchTheTargets()
    {
        PaletteResult result = Compose("250 eur to usd, gbp, jpy");

        Assert.Equal(result.TargetRows, result.TargetSlots);
    }

    [Fact]
    public void SingleTarget_OneSlot_TheFirstRow()
    {
        PaletteResult result = Compose("100 uds to eur");

        Assert.Same(result.Rows[0], Assert.Single(result.TargetSlots));
    }

    [Fact]
    public void FirstTargetMissing_LaterTargetsKeepTheirSlot()
    {
        PaletteIntent intent = Interpret("250 eur to usd, gbp, jpy");
        PaletteRateSet live = Live(intent);
        var results = new Dictionary<PaletteRatePair, xRate.Core.Models.ConversionResult>();
        foreach (PaletteRatePair pair in live.Pairs)
        {
            if (pair.To == Usd || !live.Results.TryGetValue(pair, out var known)) continue;
            results[pair] = known;
        }
        var rates = new PaletteRateSet(live.Pairs, results);

        PaletteResult result = PaletteResultComposer.Compose(intent, Context(), rates, null, NoFavorites, false);

        Assert.NotEqual(QueryEvaluationStatus.Success, result.Computation.Status);
        Assert.Equal(3, result.TargetSlots.Count);
        Assert.Null(result.TargetSlots[0]);
        Assert.Equal(Gbp, result.TargetSlots[1]!.Icon!.Value);
        Assert.Equal(Jpy, result.TargetSlots[2]!.Icon!.Value);
        Assert.All(result.TargetSlots.Skip(1), r => Assert.Equal(PaletteRowKind.Result, r!.Kind));
    }
}
