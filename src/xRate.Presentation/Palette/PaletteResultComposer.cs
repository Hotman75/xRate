using xRate.Core.Currencies;
using xRate.Core.Parsing;
using xRate.Core.Rates.Adjustments;
using xRate.Presentation.Palette.Details;
using xRate.Presentation.Palette.Search;

namespace xRate.Presentation.Palette;

/// <summary>
/// Rows of a convert intent over acquired rates, fee and custom rates applied. Pure, no I/O.
/// <list type="bullet">
/// <item>One target: the rows of <see cref="ConversionRowComposer.Result(PaletteIntent, PaletteComputation, PaletteContext, PaletteFavoritesState, IReadOnlyList{string})"/>
/// (the result row, rate line as subtitle), with its Details pair.</item>
/// <item>Several targets ("250 eur to usd, gbp, jpy"): one row per target, the rate as subtitle.</item>
/// <item>Other reading of an ambiguous number: one more row in the "Other reading" section.</item>
/// <item>Corrected currency word: "uds → USD" warning tag on the first row.</item>
/// </list>
/// Successful rows are in the "Conversions" section.
/// </summary>
public static class PaletteResultComposer
{
    /// <param name="intent">Convert (or error) intent.</param>
    /// <param name="context">Culture, texts and default pair.</param>
    /// <param name="rates">Rates of every pair of <paramref name="intent"/> (<see cref="PaletteRateAcquirer.PairsOf"/>).</param>
    /// <param name="adjustment">Fee and custom rates (preferences.json); null = none.</param>
    /// <param name="favorites">Favorites state (Add / Remove from favorites).</param>
    /// <param name="withPairActions">Adds History and Swap currencies to the rows of a single pair (<see cref="PairResultActions"/>).</param>
    public static PaletteResult Compose(
        PaletteIntent intent, PaletteContext context, PaletteRateSet rates, RateAdjustment? adjustment, PaletteFavoritesState favorites,
        bool withPairActions) =>
        Compose(intent, context, rates, adjustment, favorites, withPairActions, receipt: null);

    /// <summary>
    /// Same as <see cref="Compose(PaletteIntent, PaletteContext, PaletteRateSet, RateAdjustment?, PaletteFavoritesState, bool)"/>;
    /// with <paramref name="withPairActions"/> and a <paramref name="receipt"/> info, the result rows of a single pair
    /// also get Copy rate, Copy sentence, Copy receipt and Create alert (<see cref="ResultCopyVariants"/>).
    /// </summary>
    public static PaletteResult Compose(
        PaletteIntent intent, PaletteContext context, PaletteRateSet rates, RateAdjustment? adjustment, PaletteFavoritesState favorites,
        bool withPairActions, Conversions.ReceiptRatesInfo? receipt)
    {
        ArgumentNullException.ThrowIfNull(intent);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(rates);
        ArgumentNullException.ThrowIfNull(favorites);

        // Dated set: custom rates ignored, only the dated market rate (with the fee) counts.
        adjustment = adjustment?.ForDate(rates.AsOf);
        var scope = new Scope(
            context, rates, adjustment, PaletteAdjustments.Decorate(rates.Lookup, adjustment), favorites, withPairActions,
            withPairActions ? receipt : null);

        IReadOnlyList<PaletteIntent> targets = PaletteReadings.PerTarget(intent);
        (PaletteComputation computation, List<PaletteRow> rows, List<PaletteRow?> slots) = targets.Count == 1
            ? Single(intent, scope)
            : Several(targets, intent.Query!.Targets, scope);

        if (computation.Status != QueryEvaluationStatus.Success) return Result(computation, rows, slots);

        if (intent.Query is { IsCorrected: true } query && rows.Count > 0)
        {
            PaletteRow first = rows[0];
            rows[0] = first with { Tags = [.. first.Tags, .. CorrectionTags(query, context)] };
            if (slots.Count > 0 && ReferenceEquals(slots[0], first)) slots[0] = rows[0];
        }

        if (PaletteReadings.Alternative(intent) is { } other && OtherReadingRow(other, scope) is { } otherRow) rows.Add(otherRow);
        return Result(computation, rows, slots);
    }

    /// <summary>Result whose <see cref="PaletteResult.TargetRows"/> are the converted slots, in target order.</summary>
    private static PaletteResult Result(PaletteComputation computation, List<PaletteRow> rows, List<PaletteRow?> slots) =>
        new(computation, rows, [.. slots.OfType<PaletteRow>()]) { TargetSlots = slots };

    /// <summary>"uds → USD" warning tags of the corrected words, "Did you mean USD?" as tooltip.</summary>
    public static IReadOnlyList<PaletteTag> CorrectionTags(ConversionQuery query, PaletteContext context)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(context);
        IPaletteTexts texts = context.Texts;
        var tags = new List<PaletteTag>(query.Corrections.Count);
        foreach (QueryCorrection correction in query.Corrections)
        {
            string code = correction.Currency.Value;
            tags.Add(new PaletteTag(texts.TagCorrection(correction.Typed, code), PaletteTagTone.Warning, texts.DidYouMean(code)));
        }
        return tags;
    }

    /// <summary>One target: rows as before, plus the Details pair and the section.</summary>
    private static (PaletteComputation, List<PaletteRow>, List<PaletteRow?>) Single(PaletteIntent intent, Scope scope)
    {
        PaletteComputation computation = PaletteCalculator.Compute(intent, scope.Context, scope.Lookup);
        IReadOnlyList<string> tags = PaletteAdjustments.Tags(scope.Rates, scope.Adjustment, scope.Context);
        IReadOnlyList<PaletteRow> rows = ConversionRowComposer.Result(intent, computation, scope.Context, scope.Favorites, tags);
        if (scope.WithPairActions) rows = PairResultActions.Apply(rows, intent, computation, scope.Context);
        if (computation.Status != QueryEvaluationStatus.Success) return (computation, [.. rows], [null]);

        PaletteDetailsSeed? seed = SeedOf(computation, scope);
        var result = new List<PaletteRow>(rows.Count);
        foreach (PaletteRow row in rows)
        {
            bool pairRow = row.Kind is PaletteRowKind.Result or PaletteRowKind.Rate;
            result.Add(WithCopyVariants(row with { Section = scope.Context.Texts.SectionConversions, Details = pairRow ? seed : row.Details }, scope));
        }
        return (computation, result, [result.Count > 0 ? result[0] : null]);
    }

    /// <summary>Several targets: one row per target ("270.85 USD" / "1 EUR = 1.0834 USD"); a failed target shows its error row.</summary>
    private static (PaletteComputation, List<PaletteRow>, List<PaletteRow?>) Several(
        IReadOnlyList<PaletteIntent> targets, IReadOnlyList<CurrencyCode> allTargets, Scope scope)
    {
        PaletteContext context = scope.Context;
        var rows = new List<PaletteRow>(targets.Count);
        var slots = new List<PaletteRow?>(targets.Count);
        bool converted = false;
        PaletteComputation? first = null;

        foreach (PaletteIntent target in targets)
        {
            PaletteComputation computation = PaletteCalculator.Compute(target, context, scope.Lookup);
            first ??= computation;
            IReadOnlyList<string> tags = PaletteAdjustments.Tags(
                PaletteRateAcquirer.PairsOf(target, context), scope.Adjustment, scope.Rates.AsOf, scope.Rates.EffectiveDate, context);
            IReadOnlyList<PaletteRow> rows1 = ConversionRowComposer.Result(target, computation, context, scope.Favorites, tags);
            if (computation.Status != QueryEvaluationStatus.Success)
            {
                if (rows1.Count > 0) rows.Add(rows1[0]);
                slots.Add(null);
                continue;
            }

            if (scope.WithPairActions) rows1 = PairResultActions.Apply(rows1, target, computation, context, allTargets);
            PaletteRow row = rows1[0];
            if (computation.Lines is [{ Rate: { } rate } line] && computation.Target is { } to)
            {
                row = row with { Subtitle = PaletteFormat.RateLine(line.Currency, rate, to, context.Culture), Details = SeedOf(computation, scope) };
            }

            // Sync badges once, on the first row of the list.
            row = WithCopyVariants(row with { Section = context.Texts.SectionConversions, WithSyncInfo = !converted }, scope);
            converted = true;
            rows.Add(row);
            slots.Add(row);
        }

        return (first!, rows, slots);
    }

    /// <summary>Row of the other reading ("1.23 USD" / "Other reading: 1.234 EUR"); null when it does not convert.</summary>
    private static PaletteRow? OtherReadingRow(PaletteIntent other, Scope scope)
    {
        PaletteContext context = scope.Context;
        if (other.Query is not { Terms.Count: > 0 } query) return null;

        PaletteComputation computation = PaletteCalculator.Compute(other, context, scope.Lookup);
        if (computation.Status != QueryEvaluationStatus.Success) return null;

        IReadOnlyList<string> tags = PaletteAdjustments.Tags(
            PaletteRateAcquirer.PairsOf(other, context), scope.Adjustment, scope.Rates.AsOf, scope.Rates.EffectiveDate, context);
        IReadOnlyList<PaletteRow> rows = ConversionRowComposer.Result(other, computation, context, scope.Favorites, tags);
        if (rows.Count == 0) return null;

        var terms = query.Terms.Select(t => (t.Amount, PaletteDefaults.SourceOf(t, context))).ToList();
        string reading = $"{PaletteFormat.TermsHead(terms, context.Culture)} {terms[^1].Item2.Value}";
        return rows[0] with
        {
            Subtitle = context.Texts.OtherReading(reading),
            Section = context.Texts.SectionOtherReading,
            WithSyncInfo = false,
            Details = SeedOf(computation, scope),
        };
    }

    /// <summary>Details pair of a single-term computation; null for several terms.</summary>
    private static PaletteDetailsSeed? SeedOf(PaletteComputation computation, Scope scope)
    {
        if (computation.Lines is not [{ Rate: { } rate } line] || computation.Target is not { IsEmpty: false } to) return null;
        CurrencyCode from = line.Currency;

        double? fee = null, market = null;
        if (scope.Adjustment is { IsNone: false } adjustment
            && from != to
            && RateAdjuster.KindOf(from.Value, to.Value, adjustment) == RateAdjustmentKind.Fee)
        {
            fee = adjustment.FeePercent;
            market = PaletteCalculator.RateOf(from, to, scope.Rates.Lookup);
        }
        return new PaletteDetailsSeed(from, to, line.Amount, rate, market, fee, scope.Rates.AsOf);
    }

    /// <summary><paramref name="row"/> with the copy variants of <see cref="ResultCopyVariants"/> when the scope has a receipt info.</summary>
    private static PaletteRow WithCopyVariants(PaletteRow row, Scope scope) =>
        scope.Receipt is { } info ? ResultCopyVariants.Apply(row, scope.Adjustment, info, scope.Context) : row;

    private sealed record Scope(
        PaletteContext Context,
        PaletteRateSet Rates,
        RateAdjustment? Adjustment,
        PaletteRateLookup Lookup,
        PaletteFavoritesState Favorites,
        bool WithPairActions,
        Conversions.ReceiptRatesInfo? Receipt);
}
