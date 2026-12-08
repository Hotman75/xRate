using System.Globalization;

namespace xRate.Presentation.Palette.Dock;

/// <summary>
/// Right-click menu of a Dock pair (band entry or pinned pair): "Copy rate" (plain, no grouping, decimal separator of the
/// copies) and "Copy sentence" ("1 EUR = 1.0834 USD", display culture, like the sentence copy of the result rows). Nothing
/// without a usable rate. Pure.
/// </summary>
public static class DockCopyActions
{
    /// <summary>Copy actions of <paramref name="entry"/>; empty when its rate is unknown, not finite or not positive.</summary>
    /// <param name="culture">Display culture (sentence).</param>
    /// <param name="copyCulture">Culture of the formatted copies (<see cref="Formatting.CopyCulture.Resolve"/>).</param>
    public static IReadOnlyList<PaletteAction> For(DockTickerEntry entry, IPaletteTexts texts, CultureInfo culture, CultureInfo copyCulture)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(texts);
        ArgumentNullException.ThrowIfNull(culture);
        ArgumentNullException.ThrowIfNull(copyCulture);
        if (entry.Rate is not { } rate || !double.IsFinite(rate) || rate <= 0) return [];

        return
        [
            PaletteActions.Copy(texts.CopyRate, PaletteCopyTexts.Rate(rate, copyCulture)),
            PaletteActions.Copy(texts.CopySentence, PaletteFormat.RateLine(entry.From, rate, entry.To, culture)),
        ];
    }
}
