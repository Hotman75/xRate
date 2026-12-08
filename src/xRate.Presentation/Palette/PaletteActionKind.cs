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

    /// <summary>Refresh the rates in the background, palette kept open (v1 "Refresh rates").</summary>
    RefreshRates,

    // ---------- Extension pages and actions: appended at the end, existing values unchanged ----------

    /// <summary>Open the history page of <see cref="PaletteAction.Base"/> / <see cref="PaletteAction.Quote"/>.</summary>
    OpenHistory,

    /// <summary>Replace the search text of the page with <see cref="PaletteAction.Text"/> (swap the pair).</summary>
    ReplaceQuery,

    /// <summary>Move the favorite <see cref="PaletteAction.Base"/> one place up.</summary>
    MoveFavoriteUp,

    /// <summary>Move the favorite <see cref="PaletteAction.Base"/> one place down.</summary>
    MoveFavoriteDown,

    /// <summary>Open the recent conversions page.</summary>
    OpenRecentConversions,

    /// <summary>Open the rate alerts page.</summary>
    OpenAlerts,

    /// <summary>Open the fee form.</summary>
    OpenFees,

    /// <summary>Open the clipboard conversion page.</summary>
    OpenClipboard,

    /// <summary>
    /// Open the <c>xrate://</c> link <see cref="PaletteAction.Text"/> in the app (Store page when missing), e.g. "Create
    /// alert" (<see cref="PaletteDeepLinks.Alert"/>).
    /// </summary>
    OpenLink,

    /// <summary>Open the main "xRate" page (empty recent conversions: "Convert an amount").</summary>
    OpenMain
}
