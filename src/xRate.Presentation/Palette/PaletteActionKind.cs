namespace xRate.Presentation.Palette;

/// <summary>What a palette action does (the extension maps it to a Command Palette command).</summary>
public enum PaletteActionKind
{
    /// <summary>No action (informative row).</summary>
    None,

    /// <summary>Copy <see cref="PaletteAction.Text"/> to the clipboard.</summary>
    CopyText,

    /// <summary>Open the desktop app on <see cref="PaletteAction.Base"/> / <see cref="PaletteAction.Quote"/>.</summary>
    OpenPair,

    /// <summary>Add <see cref="PaletteAction.Base"/> to the shared favorites.</summary>
    AddFavorite,

    /// <summary>Remove <see cref="PaletteAction.Base"/> from the shared favorites.</summary>
    RemoveFavorite,

    /// <summary>Open the favorites page.</summary>
    OpenFavorites,

    /// <summary>Open the currency catalog page.</summary>
    OpenCatalog,

    /// <summary>Open the settings page.</summary>
    OpenSettings,

    /// <summary>Launch the desktop app.</summary>
    LaunchApp,

    /// <summary>Refresh the rates in the background, palette kept open (v1 "Refresh rates"). Added by Lot B.</summary>
    RefreshRates,

    // ---------- Lot E (docs/v2/PHASE11-EXT.md): appended at the end, existing values unchanged ----------

    /// <summary>Open the history page of <see cref="PaletteAction.Base"/> / <see cref="PaletteAction.Quote"/> (E2).</summary>
    OpenHistory,

    /// <summary>Replace the search text of the page with <see cref="PaletteAction.Text"/> (E4: swap the pair).</summary>
    ReplaceQuery,

    /// <summary>Move the favorite <see cref="PaletteAction.Base"/> one place up (E6).</summary>
    MoveFavoriteUp,

    /// <summary>Move the favorite <see cref="PaletteAction.Base"/> one place down (E6).</summary>
    MoveFavoriteDown,

    /// <summary>Open the recent conversions page (E3).</summary>
    OpenRecentConversions,

    /// <summary>Open the rate alerts page (E7).</summary>
    OpenAlerts,

    /// <summary>Open the fee form (E9).</summary>
    OpenFees,

    /// <summary>Open the clipboard conversion page (E8).</summary>
    OpenClipboard
}
