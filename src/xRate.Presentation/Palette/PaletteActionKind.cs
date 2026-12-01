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
    RefreshRates
}
