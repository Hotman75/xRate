using xRate.Core.Currencies;
using xRate.Presentation.Palette.Details;

namespace xRate.Presentation.Palette;

/// <summary>
/// Rows of the favorites page (source amount, then one row per favorite). Pure, no I/O.
/// </summary>
/// <remarks>
/// Source row "250.00 EUR" (sync info, Refresh rates), then the typed target if any, then the favorites in their
/// order: "271.35 USD" / "US Dollar · 1 EUR = 1.0854 USD". No favorite: "No favorites yet". Preferences unavailable
/// (preferences.json absent): rows of the in-memory state, then "Open xRate to manage favorites".
/// </remarks>
public static class FavoritesRowComposer
{
    /// <summary>Favorites rows for <paramref name="intent"/> (amount and optional source read from the query).</summary>
    public static IReadOnlyList<PaletteRow> Build(
        PaletteIntent intent, PaletteFavoritesState favorites, PaletteContext context, PaletteRateLookup rates) =>
        Build(intent, favorites, context, rates, catalog: null);

    /// <summary>
    /// Same as <see cref="Build(PaletteIntent, PaletteFavoritesState, PaletteContext, PaletteRateLookup)"/>, currency
    /// names read from <paramref name="catalog"/> (built-in v1 names when null or unknown).
    /// </summary>
    public static IReadOnlyList<PaletteRow> Build(
        PaletteIntent intent, PaletteFavoritesState favorites, PaletteContext context, PaletteRateLookup rates, ICurrencyCatalog? catalog) =>
        Build(intent, favorites, context, rates, catalog, rates, tagsOf: null);

    /// <summary>
    /// Core of the favorites rows. <paramref name="rates"/>: market rates (amount of the view, total of a multi-term
    /// query in the source); <paramref name="valueRates"/>: rates of the favorite rows (fee and custom rates applied by
    /// <see cref="FavoritesAdjustment"/>); <paramref name="tagsOf"/>: tags of a favorite row (source, favorite), or null.
    /// <paramref name="acceptDated"/>: the lookups hold the rates of the date of the query, which is then shown
    /// instead of refused. <paramref name="feeOf"/>: fee percent applied to a favorite pair (source, favorite), null
    /// when none; the Details pane then shows the amounts before and after fees.
    /// </summary>
    internal static IReadOnlyList<PaletteRow> Build(
        PaletteIntent intent, PaletteFavoritesState favorites, PaletteContext context, PaletteRateLookup rates, ICurrencyCatalog? catalog,
        PaletteRateLookup valueRates, Func<CurrencyCode, CurrencyCode, IReadOnlyList<string>>? tagsOf, bool acceptDated = false,
        Func<CurrencyCode, CurrencyCode, double?>? feeOf = null)
    {
        ArgumentNullException.ThrowIfNull(intent);
        ArgumentNullException.ThrowIfNull(favorites);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(rates);
        ArgumentNullException.ThrowIfNull(valueRates);

        if (intent.Kind == PaletteIntentKind.Error)
        {
            return ConversionRowComposer.Error(intent, context);
        }

        // The page computes from today's cache only: a dated query ("100 on 2024-03-01") is refused, never shown
        // silently at today's rates. <paramref name="acceptDated"/> = the lookups hold the dated rates.
        if (!acceptDated && intent.Query?.AsOf is not null)
        {
            IPaletteTexts errorTexts = context.Texts;
            return
            [
                new PaletteRow(
                    PaletteRowKind.Error, errorTexts.PastDatesNotSupported, string.Empty, null, PaletteActions.None,
                    PaletteActions.V1Menu(errorTexts, false), []),
            ];
        }

        FavoritesView view = FavoritesView.Read(intent, favorites, rates);
        if (view.MissingCode is not null) return ConversionRowComposer.Error(PaletteErrorKind.MissingRate, view.MissingCode, context);

        IPaletteTexts texts = context.Texts;
        var rows = new List<PaletteRow> { SourceRow(view, context, catalog) };

        List<CurrencyCode> codes = Ordered(view, favorites);
        foreach (CurrencyCode code in codes) rows.Add(FavoriteRow(view, code, favorites, context, valueRates, rates, catalog, tagsOf, feeOf, intent.Query?.AsOf));

        if (codes.Count == 0 && favorites.Available)
        {
            rows.Add(PaletteEmptyStates.Favorites(texts));
        }

        if (!favorites.Available)
        {
            rows.Add(new PaletteRow(
                PaletteRowKind.Info, texts.FavoritesOpenAppHint, string.Empty, null, PaletteActions.LaunchApp(texts),
                PaletteActions.V1Menu(texts, false), []));
        }
        return rows;
    }

    /// <summary>Typed target first, then the favorites; source and duplicates removed.</summary>
    private static List<CurrencyCode> Ordered(FavoritesView view, PaletteFavoritesState favorites)
    {
        var codes = new List<CurrencyCode>(favorites.Favorites.Count + 1);
        if (view.Target is { } target) Add(codes, target, view.Source);
        foreach (CurrencyCode code in favorites.Favorites) Add(codes, code, view.Source);
        return codes;

        static void Add(List<CurrencyCode> list, CurrencyCode code, CurrencyCode source)
        {
            if (!code.IsEmpty && code != source && !list.Contains(code)) list.Add(code);
        }
    }

    private static PaletteRow SourceRow(FavoritesView view, PaletteContext context, ICurrencyCatalog? catalog)
    {
        IPaletteTexts texts = context.Texts;
        var more = new List<PaletteAction>(6)
        {
            PaletteActions.Copy(texts.CopyWithCode, PaletteCopyTexts.ResultWithCode(view.Amount, view.Source, context.CopyCulture)),
            PaletteActions.Copy(texts.CopyRawValue, PaletteCopyTexts.Raw(view.Amount, PaletteCopyTexts.AmountDecimals)),
        };
        PaletteActions.AddV1Menu(more, texts, withRefresh: true);

        return new PaletteRow(
            PaletteRowKind.Source,
            PaletteFormat.Money(view.Amount, view.Source, context.Culture),
            PaletteCurrencyNames.Prefix(PaletteCurrencyNames.NameOf(view.Source, catalog), texts.FavoriteSourceSubtitle),
            view.Source,
            PaletteActions.Copy(texts.CopyResult, PaletteCopyTexts.Result(view.Amount, context.CopyCulture)),
            more,
            [],
            WithSyncInfo: true);
    }

    private static PaletteRow FavoriteRow(
        FavoritesView view, CurrencyCode code, PaletteFavoritesState favorites, PaletteContext context,
        PaletteRateLookup rates, PaletteRateLookup marketRates, ICurrencyCatalog? catalog,
        Func<CurrencyCode, CurrencyCode, IReadOnlyList<string>>? tagsOf, Func<CurrencyCode, CurrencyCode, double?>? feeOf,
        DateOnly? asOf)
    {
        IPaletteTexts texts = context.Texts;
        string? name = PaletteCurrencyNames.NameOf(code, catalog);
        double? rate = PaletteCalculator.RateOf(view.Source, code, rates);

        var more = new List<PaletteAction>(9);
        PaletteAction primary = PaletteActions.None;
        string title;
        string subtitle;
        if (rate is { } r)
        {
            double value = view.Amount * r;
            title = PaletteFormat.Money(value, code, context.Culture);
            subtitle = PaletteCurrencyNames.Prefix(name, PaletteFormat.RateLine(view.Source, r, code, context.Culture));
            primary = PaletteActions.Copy(texts.CopyResult, PaletteCopyTexts.Result(value, context.CopyCulture));
            more.Add(PaletteActions.Copy(texts.CopyWithCode, PaletteCopyTexts.ResultWithCode(value, code, context.CopyCulture)));
            more.Add(PaletteActions.Copy(texts.CopyRawValue, PaletteCopyTexts.Raw(value, PaletteCopyTexts.AmountDecimals)));
        }
        else
        {
            title = $"{Formatting.AmountFormatter.Unknown} {code.Value}";
            subtitle = PaletteCurrencyNames.Prefix(name, texts.MissingRate(code.Value));
        }

        PaletteActions.AddIf(more, PaletteActions.OpenPair(texts, view.Source, code));
        // No shortcut on Remove here: the next favorite takes the selection, a repeated shortcut would remove it too.
        PaletteActions.AddIf(more, PaletteActions.ToggleFavorite(texts, code, favorites, removeShortcut: false));
        PaletteActions.AddV1Menu(more, texts, withRefresh: true);

        IReadOnlyList<string> tags = rate is not null && tagsOf is not null ? tagsOf(view.Source, code) : [];
        // Details pane: the pair of the view at the shown rate (fee or custom rate included); with a fee, the market rate
        // too, so the pane shows the amounts before and after fees as for the main page result.
        PaletteDetailsSeed? details = null;
        if (rate is { } shown && code != view.Source)
        {
            double? fee = feeOf?.Invoke(view.Source, code);
            double? market = fee is not null ? PaletteCalculator.RateOf(view.Source, code, marketRates) : null;
            details = new PaletteDetailsSeed(view.Source, code, view.Amount, shown, market, market is null ? null : fee, asOf);
        }
        return new PaletteRow(PaletteRowKind.Favorite, title, subtitle, code, primary, more, PaletteTag.From(tags), Details: details);
    }
}
