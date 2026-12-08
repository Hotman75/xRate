using xRate.Core.Currencies;
using xRate.Core.Parsing;
using xRate.Presentation.Conversions;
using xRate.Presentation.Palette.Details;

namespace xRate.Presentation.Palette;

/// <summary>
/// Rows of the main page (home, pending, result, error). Pure, no I/O.
/// v1 rows are kept (titles, subtitles, copy commands, menu order); extra actions are added after the v1 menu
/// (Ctrl+Enter still runs "Supported Currencies"): Copy with code, Copy raw value (v1 copy), Open in xRate,
/// Add/Remove from favorites, Favorites.
/// </summary>
public static class ConversionRowComposer
{
    /// <summary>Home rows (empty query); <paramref name="defaultRate"/> is the rate of the default pair, if known.</summary>
    /// <remarks>
    /// "Enter Amount...", then the default rate (Copy Rate, inverse rate as subtitle, sync info; v1 placeholder
    /// "1 EUR = ... USD" while unknown), then the "Favorites" row.
    /// </remarks>
    public static IReadOnlyList<PaletteRow> Home(PaletteContext context, double? defaultRate)
    {
        ArgumentNullException.ThrowIfNull(context);
        IPaletteTexts texts = context.Texts;
        CurrencyCode from = context.DefaultSource;
        CurrencyCode to = context.DefaultTarget;

        var rows = new List<PaletteRow>(3)
        {
            Info(PaletteRowKind.Hint, texts.EnterAmount, null, PaletteActions.None, context, withRefresh: false),
        };

        if (defaultRate is { } rate && double.IsFinite(rate) && rate > 0)
        {
            // Details pane of the default pair (rate, freshness, statistics), built when shown.
            rows.Add(RateRow(from, rate, to, context) with { Details = new PaletteDetailsSeed(from, to, 1, rate) });
        }
        else
        {
            rows.Add(new PaletteRow(
                PaletteRowKind.Rate, $"1 {from.Value} = ... {to.Value}", string.Empty, NullIfEmpty(from), PaletteActions.None,
                PaletteActions.V1Menu(texts, withRefresh: true), []));
        }

        rows.Add(Info(PaletteRowKind.Info, texts.Favorites, null, PaletteActions.OpenFavorites(texts), context, withRefresh: false));
        return rows;
    }

    /// <summary>Rows shown while rates are loading for <paramref name="intent"/> (v1 "100 USD to EUR").</summary>
    public static IReadOnlyList<PaletteRow> Pending(PaletteIntent intent, PaletteContext context)
    {
        ArgumentNullException.ThrowIfNull(intent);
        ArgumentNullException.ThrowIfNull(context);
        if (intent.Kind == PaletteIntentKind.Error) return Error(intent.Error ?? PaletteErrorKind.AmountError, intent.ErrorDetail, context);
        if (intent.Kind != PaletteIntentKind.Convert || intent.Query is not { Terms.Count: > 0 } query) return [];

        var terms = query.Terms.Select(t => (t.Amount, PaletteDefaults.SourceOf(t, context))).ToList();
        CurrencyCode to = PaletteDefaults.TargetOf(query, context);
        string title = context.Texts.PendingConversion(
            PaletteFormat.TermsHead(terms, context.Culture), terms[^1].Item2.Value, to.Value);

        return [Info(PaletteRowKind.Info, title, NullIfEmpty(to), PaletteActions.None, context, withRefresh: false)];
    }

    /// <summary>Result rows (total, rate, terms) with copy, open and favorite actions.</summary>
    /// <remarks>
    /// One term: the result row alone ("91.17 EUR", subtitle "1 USD = 0.9117 EUR"), with the rate copies and sync
    /// info of the former v1 rate row (the inverse rate is shown by the Details pane).
    /// Several terms: total row (sync info), then one row per term; no single rate row.
    /// A failed computation gives the matching error row.
    /// </remarks>
    public static IReadOnlyList<PaletteRow> Result(
        PaletteIntent intent, PaletteComputation computation, PaletteContext context, PaletteFavoritesState favorites) =>
        Result(intent, computation, context, favorites, []);

    /// <summary>
    /// Result rows with <paramref name="tags"/> (fee, custom rate, rate date; see
    /// <see cref="PaletteAdjustments.Tags"/>) on the result row. A missing rate of a dated query reads
    /// "No rate for BTC on Mar 1, 2024" (<see cref="PaletteErrorKind.MissingDatedRate"/>).
    /// </summary>
    public static IReadOnlyList<PaletteRow> Result(
        PaletteIntent intent, PaletteComputation computation, PaletteContext context, PaletteFavoritesState favorites,
        IReadOnlyList<string> tags)
    {
        ArgumentNullException.ThrowIfNull(intent);
        ArgumentNullException.ThrowIfNull(computation);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(favorites);
        ArgumentNullException.ThrowIfNull(tags);

        if (intent.Kind == PaletteIntentKind.Error) return Error(intent.Error ?? PaletteErrorKind.AmountError, intent.ErrorDetail, context);
        if (computation.Status != QueryEvaluationStatus.Success || computation.Total is not { } total
            || computation.Target is not { IsEmpty: false } to || computation.Lines.Count == 0)
        {
            PaletteErrorKind error = PaletteErrorMapper.FromEvaluation(computation.Status);
            DateOnly? asOf = intent.Query?.AsOf;
            if (error == PaletteErrorKind.MissingRate && asOf is not null) error = PaletteErrorKind.MissingDatedRate;
            return Error(error, error is PaletteErrorKind.MissingRate or PaletteErrorKind.MissingDatedRate ? computation.MissingCode : null, context, asOf);
        }

        if (computation.Lines.Count == 1)
        {
            // One row: the rate line as subtitle; the actions and sync info of the former rate row move to it.
            PaletteLine line = computation.Lines[0];
            double rate = line.Rate ?? 1;
            PaletteRow result = ValueRow(
                PaletteRowKind.Result, total, to,
                PaletteFormat.RateLine(line.Currency, rate, to, context.Culture),
                line.Currency, context, favorites, withSyncInfo: line.Currency != to, tags: tags);
            return [WithRateCopies(result, rate, context)];
        }

        var rows = new List<PaletteRow>(computation.Lines.Count + 1)
        {
            ValueRow(PaletteRowKind.Result, total, to, context.Texts.TotalSubtitle, openFrom: null, context, favorites, withSyncInfo: true, tags: tags),
        };
        foreach (PaletteLine line in computation.Lines)
        {
            double converted = line.Converted ?? 0;
            rows.Add(ValueRow(
                PaletteRowKind.Term, converted, to,
                PaletteFormat.Equation(line.Amount, line.Currency, converted, to, context.Culture),
                line.Currency, context, favorites: null, withSyncInfo: false, icon: line.Currency));
        }
        return rows;
    }

    /// <summary>Error row for <paramref name="error"/> (<paramref name="detail"/>: word or code).</summary>
    public static IReadOnlyList<PaletteRow> Error(PaletteErrorKind error, string? detail, PaletteContext context) =>
        Error(error, detail, context, null);

    /// <summary>
    /// Error row of an error <paramref name="intent"/>: same title as
    /// <see cref="Error(PaletteErrorKind, string?, PaletteContext)"/>, plus "Did you mean MXN, ARS...?" as subtitle when
    /// the intent carries <see cref="PaletteIntent.Candidates"/> (ambiguous currency).
    /// </summary>
    public static IReadOnlyList<PaletteRow> Error(PaletteIntent intent, PaletteContext context)
    {
        ArgumentNullException.ThrowIfNull(intent);
        ArgumentNullException.ThrowIfNull(context);
        IReadOnlyList<PaletteRow> rows = Error(intent.Error ?? PaletteErrorKind.AmountError, intent.ErrorDetail, context, null);
        if (intent.Candidates.Count == 0) return rows;

        string subtitle = context.Texts.DidYouMean(PaletteAmbiguityCandidates.Join(intent.Candidates));
        return [rows[0] with { Subtitle = subtitle }];
    }

    /// <summary>
    /// Error row; <paramref name="asOf"/>: requested date of a dated query, shown by
    /// <see cref="PaletteErrorKind.MissingDatedRate"/> ("No rate for BTC on Mar 1, 2024").
    /// </summary>
    public static IReadOnlyList<PaletteRow> Error(PaletteErrorKind error, string? detail, PaletteContext context, DateOnly? asOf)
    {
        ArgumentNullException.ThrowIfNull(context);
        IPaletteTexts texts = context.Texts;
        string word = detail ?? string.Empty;
        string title = error switch
        {
            PaletteErrorKind.AmountTooHigh => texts.AmountTooHigh,
            PaletteErrorKind.UnknownCurrency => texts.UnknownCurrency(word),
            PaletteErrorKind.AmbiguousCurrency => texts.AmbiguousCurrency(word),
            PaletteErrorKind.DivisionByZero => texts.DivisionByZero,
            PaletteErrorKind.MissingTarget => texts.MissingTarget,
            PaletteErrorKind.MissingRate => texts.MissingRate(word),
            PaletteErrorKind.InvalidDate => texts.InvalidDate,
            PaletteErrorKind.DateInFuture => texts.DateInFuture,
            PaletteErrorKind.DateTooOld => texts.NoRatesBefore,
            PaletteErrorKind.MissingDatedRate => asOf is { } date
                ? texts.NoRateForOn(word, ConversionDateFormatter.LongDate(date, context.Culture))
                : texts.MissingRate(word),
            _ => texts.AmountError,
        };

        // A missing rate can be fixed by a refresh; the v1 errors had no "Refresh rates".
        bool withRefresh = error is PaletteErrorKind.MissingRate or PaletteErrorKind.MissingDatedRate;
        return [Info(PaletteRowKind.Error, title, null, PaletteActions.None, context, withRefresh)];
    }

    /// <summary>
    /// Row of an amount <paramref name="value"/> in <paramref name="code"/>: Copy Result; menu: v1 menu with Refresh
    /// rates first (Ctrl+Enter = Supported Currencies, v1), then Copy with code,
    /// Copy raw value, Open in xRate (<paramref name="openFrom"/> → <paramref name="code"/>), Add/Remove from favorites,
    /// Favorites.
    /// </summary>
    private static PaletteRow ValueRow(
        PaletteRowKind kind,
        double value,
        CurrencyCode code,
        string subtitle,
        CurrencyCode? openFrom,
        PaletteContext context,
        PaletteFavoritesState? favorites,
        bool withSyncInfo,
        CurrencyCode? icon = null,
        IReadOnlyList<string>? tags = null)
    {
        IPaletteTexts texts = context.Texts;
        var more = new List<PaletteAction>(9);
        PaletteActions.AddV1Menu(more, texts, withRefresh: true); // first: Ctrl+Enter stays "Supported Currencies" (v1)
        more.Add(PaletteActions.Copy(texts.CopyWithCode, PaletteCopyTexts.ResultWithCode(value, code, context.CopyCulture)));
        more.Add(PaletteActions.Copy(texts.CopyRawValue, PaletteCopyTexts.Raw(value, PaletteCopyTexts.AmountDecimals)));
        if (openFrom is { } from) PaletteActions.AddIf(more, PaletteActions.OpenPair(texts, from, code));
        if (favorites is not null) PaletteActions.AddIf(more, PaletteActions.ToggleFavorite(texts, code, favorites));
        more.Add(PaletteActions.OpenFavorites(texts));

        return new PaletteRow(
            kind,
            PaletteFormat.Money(value, code, context.Culture),
            subtitle,
            icon ?? code,
            PaletteActions.Copy(texts.CopyResult, PaletteCopyTexts.Result(value, context.CopyCulture)),
            more,
            PaletteTag.From(tags ?? []),
            WithSyncInfo: withSyncInfo);
    }

    /// <summary>
    /// v1 rate row "1 USD = 0.9117 EUR", inverse rate as subtitle, Copy Rate; sync info unless the currencies are
    /// identical (v1: an identity result has no sync suffix).
    /// </summary>
    internal static PaletteRow RateRow(CurrencyCode from, double rate, CurrencyCode to, PaletteContext context, IReadOnlyList<string>? tags = null)
    {
        IPaletteTexts texts = context.Texts;
        var more = new List<PaletteAction>(7);
        PaletteActions.AddV1Menu(more, texts, withRefresh: true); // first: Ctrl+Enter stays "Supported Currencies" (v1)
        more.Add(PaletteActions.Copy(texts.CopyRawValue, PaletteCopyTexts.Raw(rate, PaletteCopyTexts.RateDecimals)));
        PaletteActions.AddIf(more, PaletteActions.OpenPair(texts, from, to));
        more.Add(PaletteActions.OpenFavorites(texts));

        return new PaletteRow(
            PaletteRowKind.Rate,
            PaletteFormat.RateLine(from, rate, to, context.Culture),
            PaletteFormat.InverseRateLine(from, rate, to, context.Culture),
            NullIfEmpty(from),
            PaletteActions.Copy(texts.CopyRate, PaletteCopyTexts.Rate(rate, context.CopyCulture)),
            more,
            PaletteTag.From(tags ?? []),
            WithSyncInfo: from != to);
    }

    /// <summary>
    /// <paramref name="row"/> with the copies of the former rate row appended to its menu: Copy Rate (formatted,
    /// <see cref="PaletteShortcuts.CopyRate"/>) and Copy raw rate. <see cref="ResultCopyVariants"/> does not add its
    /// own Copy Rate again.
    /// </summary>
    private static PaletteRow WithRateCopies(PaletteRow row, double rate, PaletteContext context)
    {
        if (!double.IsFinite(rate) || rate <= 0) return row;
        IPaletteTexts texts = context.Texts;
        return row with
        {
            More =
            [
                .. row.More,
                PaletteActions.Copy(texts.CopyRate, PaletteCopyTexts.Rate(rate, context.CopyCulture)) with { Shortcut = PaletteShortcuts.CopyRate },
                PaletteActions.Copy(texts.CopyRawRate, PaletteCopyTexts.Raw(rate, PaletteCopyTexts.RateDecimals)),
            ],
        };
    }

    /// <summary>Informative row (hint, pending, error, Favorites link) with the v1 menu.</summary>
    private static PaletteRow Info(
        PaletteRowKind kind, string title, CurrencyCode? icon, PaletteAction primary, PaletteContext context, bool withRefresh) =>
        new(kind, title, string.Empty, icon, primary, PaletteActions.V1Menu(context.Texts, withRefresh), []);

    private static CurrencyCode? NullIfEmpty(CurrencyCode code) => code.IsEmpty ? null : code;
}
