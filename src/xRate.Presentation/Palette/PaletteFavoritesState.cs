using xRate.Core.Currencies;

namespace xRate.Presentation.Palette;

/// <summary>
/// Shared favorites as seen by the palette (preferences.json): <paramref name="Available"/> is false when the file
/// cannot be read (add/remove actions hidden); <paramref name="Source"/> is the favorites source currency;
/// <paramref name="Max"/> the limit (<c>AppPreferences.MaxFavorites</c>).
/// </summary>
public sealed record PaletteFavoritesState(bool Available, CurrencyCode Source, IReadOnlyList<CurrencyCode> Favorites, int Max);
