using xRate.Core.Currencies;
using xRate.Core.Parsing;

namespace xRate.Presentation.Palette;

/// <summary>
/// Evaluates a <see cref="PaletteIntentKind.Convert"/> intent with the given rates (pure, no I/O).
/// Same rules as <see cref="QueryEvaluator"/> (defaults of <see cref="PaletteDefaults"/>, rate 1 between identical
/// currencies, a rate must be finite and positive), plus one <see cref="PaletteLine"/> per term.
/// </summary>
public static class PaletteCalculator
{
    /// <summary>Total and per-term lines of <paramref name="intent"/>, rates read through <paramref name="rates"/>.</summary>
    /// <remarks>
    /// A missing rate gives <see cref="QueryEvaluationStatus.MissingRate"/>, no total, the first code without rate in
    /// <see cref="PaletteComputation.MissingCode"/>, and every line (those without rate have null rate and value).
    /// </remarks>
    public static PaletteComputation Compute(PaletteIntent intent, PaletteContext context, PaletteRateLookup rates)
    {
        ArgumentNullException.ThrowIfNull(intent);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(rates);

        if (intent.Kind != PaletteIntentKind.Convert || intent.Query is not { Terms.Count: > 0 } query)
        {
            return new PaletteComputation(QueryEvaluationStatus.NoTerms, null, null, [], null);
        }

        CurrencyCode target = PaletteDefaults.TargetOf(query, context);
        if (target.IsEmpty) return new PaletteComputation(QueryEvaluationStatus.MissingCurrency, null, null, [], null);

        var lines = new List<PaletteLine>(query.Terms.Count);
        string? missing = null;
        double total = 0;
        foreach (ConversionTerm term in query.Terms)
        {
            CurrencyCode source = PaletteDefaults.SourceOf(term, context);
            if (source.IsEmpty) return new PaletteComputation(QueryEvaluationStatus.MissingCurrency, null, target, [], null);

            double? rate = RateOf(source, target, rates);
            if (rate is not { } r)
            {
                missing ??= source.Value;
                lines.Add(new PaletteLine(term.Amount, source, null, null));
                continue;
            }

            double converted = term.Amount * r;
            total += converted;
            lines.Add(new PaletteLine(term.Amount, source, r, converted));
        }

        if (missing is not null) return new PaletteComputation(QueryEvaluationStatus.MissingRate, null, target, lines, missing);
        if (!double.IsFinite(total)) return new PaletteComputation(QueryEvaluationStatus.NotFinite, null, target, lines, null);
        return new PaletteComputation(QueryEvaluationStatus.Success, total, target, lines, null);
    }

    /// <summary>Rate <paramref name="from"/> → <paramref name="to"/>: 1 when identical, null when unknown or unusable.</summary>
    internal static double? RateOf(CurrencyCode from, CurrencyCode to, PaletteRateLookup rates)
    {
        if (from == to) return 1;
        double? found = rates(from.Value, to.Value);
        return found is { } value && double.IsFinite(value) && value > 0 ? value : null;
    }
}
