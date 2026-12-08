using xRate.Core.Currencies;
using xRate.Core.Parsing;

namespace xRate.Presentation.Palette;

/// <summary>
/// The single-target intents a convert intent stands for: one per target of "100 usd to eur, gbp, jpy"
/// (<see cref="ConversionQuery.Targets"/>), and the other reading of an ambiguous number
/// (<see cref="ConversionQuery.AlternativeReading"/>, first target only). Each of them is computed by
/// <see cref="PaletteCalculator"/> as before. Pure.
/// </summary>
public static class PaletteReadings
{
    /// <summary>
    /// One intent per target, in input order; <paramref name="intent"/> itself (single item) when it has at most one
    /// target or is not a conversion, so that single-target results stay exactly as before.
    /// </summary>
    public static IReadOnlyList<PaletteIntent> PerTarget(PaletteIntent intent)
    {
        ArgumentNullException.ThrowIfNull(intent);
        if (intent.Kind != PaletteIntentKind.Convert || intent.Query is not { ExtraTargets.Count: > 0 } query) return [intent];

        IReadOnlyList<CurrencyCode> targets = query.Targets;
        var intents = new List<PaletteIntent>(targets.Count);
        foreach (CurrencyCode target in targets)
        {
            intents.Add(intent with { Query = query with { Target = target, ExtraTargets = [], AlternativeReading = null } });
        }
        return intents;
    }

    /// <summary>
    /// Intent of the other reading of an ambiguous number, converted to the first target only; null when the query
    /// has no other reading.
    /// </summary>
    public static PaletteIntent? Alternative(PaletteIntent intent)
    {
        ArgumentNullException.ThrowIfNull(intent);
        if (intent.Kind != PaletteIntentKind.Convert || intent.Query?.AlternativeReading is not { } other) return null;
        return intent with { Query = other with { ExtraTargets = [], AlternativeReading = null } };
    }

    /// <summary>Every single-target intent of <paramref name="intent"/>: the targets, then the other reading.</summary>
    public static IReadOnlyList<PaletteIntent> All(PaletteIntent intent)
    {
        IReadOnlyList<PaletteIntent> targets = PerTarget(intent);
        return Alternative(intent) is { } other ? [.. targets, other] : targets;
    }
}
