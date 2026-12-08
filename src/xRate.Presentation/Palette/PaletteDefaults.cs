using xRate.Core.Currencies;
using xRate.Core.Parsing;

namespace xRate.Presentation.Palette;

/// <summary>
/// Defaults of an incomplete query (v1 rule): a term without currency uses <see cref="PaletteContext.DefaultSource"/>,
/// a query without target uses <see cref="PaletteContext.DefaultTarget"/> (both from settings.json v1). Pure.
/// Lets the extension resolve pairs the same way as the calculator.
/// </summary>
public static class PaletteDefaults
{
    /// <summary>Currency of <paramref name="term"/>, or the default source (may be empty).</summary>
    public static CurrencyCode SourceOf(ConversionTerm term, PaletteContext context)
    {
        ArgumentNullException.ThrowIfNull(term);
        ArgumentNullException.ThrowIfNull(context);
        return term.Currency ?? context.DefaultSource;
    }

    /// <summary>Target of <paramref name="query"/>, or the default target (may be empty).</summary>
    public static CurrencyCode TargetOf(ConversionQuery query, PaletteContext context)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(context);
        return query.Target ?? context.DefaultTarget;
    }

    /// <summary>
    /// True when every term of a <see cref="PaletteIntentKind.Convert"/> intent has the same source currency:
    /// the rate of the single pair <paramref name="from"/> → <paramref name="to"/> is enough (v1 path). False for several
    /// targets ("100 usd to eur, gbp"): one pair per target is needed.
    /// </summary>
    public static bool TryGetSinglePair(PaletteIntent intent, PaletteContext context, out CurrencyCode from, out CurrencyCode to)
    {
        ArgumentNullException.ThrowIfNull(intent);
        ArgumentNullException.ThrowIfNull(context);
        from = default;
        to = default;
        if (intent.Kind != PaletteIntentKind.Convert || intent.Query is not { Terms.Count: > 0 } query) return false;
        if (query.ExtraTargets.Count > 0) return false;

        CurrencyCode first = SourceOf(query.Terms[0], context);
        for (int i = 1; i < query.Terms.Count; i++)
        {
            if (SourceOf(query.Terms[i], context) != first) return false;
        }

        CurrencyCode target = TargetOf(query, context);
        if (first.IsEmpty || target.IsEmpty) return false;
        from = first;
        to = target;
        return true;
    }
}
