using xRate.Core.Currencies;

namespace xRate.Presentation.Palette;

/// <summary>
/// Rows of the currency catalog (header, then fiat / metals / crypto sections). Pure, no I/O.
/// </summary>
/// <remarks>
/// v1 header kept ("Code" / "Name · Symbol"), v1 rows kept (title = code, subtitle "Name · Symbol" or "Name",
/// "Copy ISO Code"). Phase 7: sections, Favorite / Source tags, Copy name, Add/Remove favorite, Open in xRate
/// (default source → currency; phase 11: source of the app when given). Input order kept inside each section.
/// Phase 11: the header carries the first section.
/// </remarks>
public static class CatalogRowComposer
{
    private static readonly CurrencyKind[] SectionOrder = [CurrencyKind.Fiat, CurrencyKind.Metal, CurrencyKind.Crypto];

    /// <summary>Catalog rows for <paramref name="currencies"/>, with favorite tags and actions.</summary>
    public static IReadOnlyList<PaletteRow> Build(
        IReadOnlyList<CurrencyInfo> currencies, PaletteFavoritesState favorites, PaletteContext context) =>
        Build(currencies, favorites, context, openFrom: null);

    /// <summary>
    /// Catalog rows whose "Open in xRate" opens <paramref name="openFrom"/> → currency (phase 11, Q5/V9: source of the
    /// app); null or empty keeps the default source of settings.json (<see cref="PaletteContext.DefaultSource"/>).
    /// </summary>
    public static IReadOnlyList<PaletteRow> Build(
        IReadOnlyList<CurrencyInfo> currencies, PaletteFavoritesState favorites, PaletteContext context, CurrencyCode? openFrom)
    {
        ArgumentNullException.ThrowIfNull(currencies);
        ArgumentNullException.ThrowIfNull(favorites);
        ArgumentNullException.ThrowIfNull(context);

        IPaletteTexts texts = context.Texts;
        CurrencyCode from = openFrom is { IsEmpty: false } source ? source : context.DefaultSource;
        var rows = new List<PaletteRow>(currencies.Count + 1)
        {
            new(PaletteRowKind.Header, texts.CurrenciesHeaderTitle, texts.CurrenciesHeaderSubtitle, null, PaletteActions.None, [], [],
                Section: FirstSection(currencies, texts)),
        };

        foreach (CurrencyKind kind in SectionOrder)
        {
            string section = SectionTitle(kind, texts);
            foreach (CurrencyInfo info in currencies)
            {
                if (info.Kind == kind) rows.Add(CurrencyRow(info, section, favorites, context, from));
            }
        }
        return rows;
    }

    /// <summary>
    /// Section of the header (phase 11, V9): that of the first currency row, so the header stays at the top of the first
    /// group instead of forming an untitled group of its own; null for an empty catalog.
    /// </summary>
    private static string? FirstSection(IReadOnlyList<CurrencyInfo> currencies, IPaletteTexts texts)
    {
        foreach (CurrencyKind kind in SectionOrder)
        {
            foreach (CurrencyInfo info in currencies)
            {
                if (info.Kind == kind) return SectionTitle(kind, texts);
            }
        }
        return null;
    }

    private static PaletteRow CurrencyRow(
        CurrencyInfo info, string section, PaletteFavoritesState favorites, PaletteContext context, CurrencyCode openFrom)
    {
        IPaletteTexts texts = context.Texts;
        CurrencyCode code = info.Code;

        var more = new List<PaletteAction>(3) { PaletteActions.Copy(texts.CopyName, info.Name) };
        PaletteActions.AddIf(more, PaletteActions.ToggleFavorite(texts, code, favorites));
        PaletteActions.AddIf(more, PaletteActions.OpenPair(texts, openFrom, code));

        var tags = new List<string>(2);
        if (code == favorites.Source) tags.Add(texts.TagSource);
        if (favorites.Favorites.Contains(code)) tags.Add(texts.TagFavorite);

        return new PaletteRow(
            PaletteRowKind.Currency,
            code.Value,
            Subtitle(info),
            code,
            PaletteActions.Copy(texts.CopyIsoCode, code.Value),
            more,
            tags,
            Section: section);
    }

    /// <summary>
    /// v1 subtitle: "Name · Symbol", or "Name" without symbol. With a localized name, the English name follows in
    /// brackets so the Command Palette filter (title + subtitle) still finds the currency by its English name.
    /// </summary>
    private static string Subtitle(CurrencyInfo info)
    {
        string name = string.IsNullOrEmpty(info.EnglishName) || string.Equals(info.EnglishName, info.Name, StringComparison.OrdinalIgnoreCase)
            ? info.Name
            : $"{info.Name} ({info.EnglishName})";
        return string.IsNullOrEmpty(info.Symbol) ? name : $"{name} · {info.Symbol}";
    }

    private static string SectionTitle(CurrencyKind kind, IPaletteTexts texts) => kind switch
    {
        CurrencyKind.Metal => texts.SectionMetals,
        CurrencyKind.Crypto => texts.SectionCrypto,
        _ => texts.SectionFiat,
    };
}
