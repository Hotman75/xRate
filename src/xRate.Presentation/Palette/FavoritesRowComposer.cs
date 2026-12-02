using xRate.Core.Currencies;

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
    /// names read from <paramref name="catalog"/> (built-in v1 names when null or unknown). Added by Lot B.
    /// </summary>
    public static IReadOnlyList<PaletteRow> Build(
        PaletteIntent intent, PaletteFavoritesState favorites, PaletteContext context, PaletteRateLookup rates, ICurrencyCatalog? catalog)
    {
        ArgumentNullException.ThrowIfNull(intent);
        ArgumentNullException.ThrowIfNull(favorites);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(rates);

        if (intent.Kind == PaletteIntentKind.Error)
        {
            return ConversionRowComposer.Error(intent.Error ?? PaletteErrorKind.AmountError, intent.ErrorDetail, context);
        }

        // The page computes from today's cache only: a dated query ("100 on 2024-03-01") is refused, never shown
        // silently at today's rates.
        if (intent.Query?.AsOf is not null)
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
        foreach (CurrencyCode code in codes) rows.Add(FavoriteRow(view, code, favorites, context, rates, catalog));

        if (codes.Count == 0 && favorites.Available)
        {
            rows.Add(new PaletteRow(
                PaletteRowKind.Info, texts.FavoritesEmpty, string.Empty, null, PaletteActions.None, PaletteActions.V1Menu(texts, false), []));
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
            PaletteActions.Copy(texts.CopyWithCode, PaletteCopyTexts.ResultWithCode(view.Amount, view.Source, context.Culture)),
            PaletteActions.Copy(texts.CopyRawValue, PaletteCopyTexts.Raw(view.Amount, PaletteCopyTexts.AmountDecimals)),
        };
        PaletteActions.AddV1Menu(more, texts, withRefresh: true);

        return new PaletteRow(
            PaletteRowKind.Source,
            PaletteFormat.Money(view.Amount, view.Source, context.Culture),
            PaletteCurrencyNames.Prefix(PaletteCurrencyNames.NameOf(view.Source, catalog), texts.FavoriteSourceSubtitle),
            view.Source,
            PaletteActions.Copy(texts.CopyResult, PaletteCopyTexts.Result(view.Amount, context.Culture)),
            more,
            [],
            WithSyncInfo: true);
    }

    private static PaletteRow FavoriteRow(
        FavoritesView view, CurrencyCode code, PaletteFavoritesState favorites, PaletteContext context,
        PaletteRateLookup rates, ICurrencyCatalog? catalog)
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
            primary = PaletteActions.Copy(texts.CopyResult, PaletteCopyTexts.Result(value, context.Culture));
            more.Add(PaletteActions.Copy(texts.CopyWithCode, PaletteCopyTexts.ResultWithCode(value, code, context.Culture)));
            more.Add(PaletteActions.Copy(texts.CopyRawValue, PaletteCopyTexts.Raw(value, PaletteCopyTexts.AmountDecimals)));
        }
        else
        {
            title = $"{Formatting.AmountFormatter.Unknown} {code.Value}";
            subtitle = PaletteCurrencyNames.Prefix(name, texts.MissingRate(code.Value));
        }

        PaletteActions.AddIf(more, PaletteActions.OpenPair(texts, view.Source, code));
        PaletteActions.AddIf(more, PaletteActions.ToggleFavorite(texts, code, favorites));
        PaletteActions.AddV1Menu(more, texts, withRefresh: true);

        return new PaletteRow(PaletteRowKind.Favorite, title, subtitle, code, primary, more, []);
    }
}
