using xRate.Core.Currencies;

namespace xRate.Presentation.Palette;

/// <summary>One filter of the currency catalog page: stable <paramref name="Id"/> (Command Palette filter id) and name.</summary>
public sealed record CatalogFilterOption(string Id, string Name);

/// <summary>
/// Filters of the currency catalog page (All / Fiat / Crypto / Metals / Favorites), applied to the currencies before
/// <see cref="CatalogRowComposer"/> (list kept, sections and header unchanged). Unknown id: All. Pure.
/// </summary>
public static class CatalogFilter
{
    public const string AllId = "all";
    public const string FiatId = "fiat";
    public const string CryptoId = "crypto";
    public const string MetalsId = "metals";
    public const string FavoritesId = "favorites";

    /// <summary>The filters in display order, named in the palette language.</summary>
    public static IReadOnlyList<CatalogFilterOption> Options(IPaletteTexts texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        return
        [
            new(AllId, texts.FilterAll),
            new(FiatId, texts.SectionFiat),
            new(CryptoId, texts.SectionCrypto),
            new(MetalsId, texts.SectionMetals),
            new(FavoritesId, texts.SectionFavorites),
        ];
    }

    /// <summary>
    /// The currencies of <paramref name="currencies"/> kept by the filter <paramref name="id"/>, order kept;
    /// <paramref name="currencies"/> itself for All (or an unknown id).
    /// </summary>
    public static IReadOnlyList<CurrencyInfo> Apply(IReadOnlyList<CurrencyInfo> currencies, string? id, PaletteFavoritesState favorites)
    {
        ArgumentNullException.ThrowIfNull(currencies);
        ArgumentNullException.ThrowIfNull(favorites);
        return id switch
        {
            FiatId => OfKind(currencies, CurrencyKind.Fiat),
            CryptoId => OfKind(currencies, CurrencyKind.Crypto),
            MetalsId => OfKind(currencies, CurrencyKind.Metal),
            FavoritesId => [.. currencies.Where(c => favorites.Favorites.Contains(c.Code))],
            _ => currencies,
        };
    }

    private static List<CurrencyInfo> OfKind(IReadOnlyList<CurrencyInfo> currencies, CurrencyKind kind) =>
        [.. currencies.Where(c => c.Kind == kind)];
}
