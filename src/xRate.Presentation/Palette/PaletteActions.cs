using xRate.Core.Currencies;

namespace xRate.Presentation.Palette;

/// <summary>Builders of the palette actions shared by the composers (labels from <see cref="IPaletteTexts"/>).</summary>
internal static class PaletteActions
{
    /// <summary>No action (informative row).</summary>
    public static PaletteAction None { get; } = new(PaletteActionKind.None, string.Empty);

    public static PaletteAction Copy(string name, string text) => new(PaletteActionKind.CopyText, name, text);

    public static PaletteAction OpenFavorites(IPaletteTexts texts) => new(PaletteActionKind.OpenFavorites, texts.Favorites);

    public static PaletteAction LaunchApp(IPaletteTexts texts) => new(PaletteActionKind.LaunchApp, texts.DesktopApp);

    /// <summary>"Open in xRate" on <paramref name="from"/> / <paramref name="to"/>; null when the currencies are identical or unknown.</summary>
    public static PaletteAction? OpenPair(IPaletteTexts texts, CurrencyCode from, CurrencyCode to) =>
        from.IsEmpty || to.IsEmpty || from == to
            ? null
            : new PaletteAction(PaletteActionKind.OpenPair, texts.OpenInXRate, Base: from, Quote: to);

    /// <summary>
    /// "Add to favorites" or "Remove from favorites" for <paramref name="code"/>; null when the favorites cannot be
    /// edited or <paramref name="code"/> is the favorites source.
    /// </summary>
    public static PaletteAction? ToggleFavorite(IPaletteTexts texts, CurrencyCode code, PaletteFavoritesState favorites) =>
        ToggleFavorite(texts, code, favorites, removeShortcut: true);

    /// <param name="removeShortcut">
    /// False on the rows of the favorites page: there the removed row disappears and the selection moves to the next
    /// favorite, so a repeated shortcut would remove the following favorites one after the other (Remove stays critical).
    /// </param>
    public static PaletteAction? ToggleFavorite(IPaletteTexts texts, CurrencyCode code, PaletteFavoritesState favorites, bool removeShortcut)
    {
        if (!favorites.Available || code.IsEmpty || code == favorites.Source) return null;
        return favorites.Favorites.Contains(code)
            ? new PaletteAction(PaletteActionKind.RemoveFavorite, texts.RemoveFromFavorites, Base: code)
            {
                Shortcut = removeShortcut ? PaletteShortcuts.ToggleFavorite : null,
                IsCritical = true,
            }
            : new PaletteAction(PaletteActionKind.AddFavorite, texts.AddToFavorites, Base: code) { Shortcut = PaletteShortcuts.ToggleFavorite };
    }

    /// <summary>
    /// v1 menu, in this order: Supported Currencies, Settings, Desktop App, then Refresh rates on the rows that
    /// showed it in v1 (results, rates). Add it before the extra actions on the main page: the Command Palette
    /// runs the first context command on Ctrl+Enter, which must stay "Supported Currencies" (v1), without a shortcut of
    /// its own. Desktop App and Refresh rates carry theirs (<see cref="PaletteShortcuts"/>).
    /// </summary>
    public static void AddV1Menu(List<PaletteAction> menu, IPaletteTexts texts, bool withRefresh)
    {
        menu.Add(new PaletteAction(PaletteActionKind.OpenCatalog, texts.SupportedCurrencies));
        menu.Add(new PaletteAction(PaletteActionKind.OpenSettings, texts.Settings));
        menu.Add(LaunchApp(texts) with { Shortcut = PaletteShortcuts.DesktopApp });
        if (withRefresh) menu.Add(new PaletteAction(PaletteActionKind.RefreshRates, texts.RefreshRates) { Shortcut = PaletteShortcuts.RefreshRates });
    }

    /// <summary>The v1 menu alone.</summary>
    public static IReadOnlyList<PaletteAction> V1Menu(IPaletteTexts texts, bool withRefresh)
    {
        var menu = new List<PaletteAction>(4);
        AddV1Menu(menu, texts, withRefresh);
        return menu;
    }

    /// <summary>Adds <paramref name="action"/> when not null.</summary>
    public static void AddIf(List<PaletteAction> menu, PaletteAction? action)
    {
        if (action is not null) menu.Add(action);
    }
}
