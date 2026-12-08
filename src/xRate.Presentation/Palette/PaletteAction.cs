using xRate.Core.Currencies;

namespace xRate.Presentation.Palette;

/// <summary>
/// An action of a palette row: <paramref name="Name"/> is the localized label; <paramref name="Text"/> the text to
/// copy (<see cref="PaletteActionKind.CopyText"/>); <paramref name="Base"/> / <paramref name="Quote"/> the currencies
/// concerned (pair to open, favorite to add or remove).
/// </summary>
public sealed record PaletteAction(
    PaletteActionKind Kind,
    string Name,
    string? Text = null,
    CurrencyCode? Base = null,
    CurrencyCode? Quote = null)
{
    /// <summary>Keyboard shortcut of the action in a row menu (<see cref="PaletteShortcuts"/>); null = none.</summary>
    public PaletteShortcut? Shortcut { get; init; }

    /// <summary>Destructive action, shown as such by the host (e.g. "Remove from favorites").</summary>
    public bool IsCritical { get; init; }
}
