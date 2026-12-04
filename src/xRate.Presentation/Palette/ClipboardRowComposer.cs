namespace xRate.Presentation.Palette;

/// <summary>
/// Rows of the "Convert clipboard" page (Lot E, E8) when the clipboard holds no query (<see cref="ClipboardQuery.Normalize"/>
/// gave null): "Nothing to convert" / "The clipboard doesn't contain an amount.", with the v1 menu. A clipboard query is
/// shown by the search pipeline like a typed one (result, error rows). Pure.
/// </summary>
public static class ClipboardRowComposer
{
    /// <summary>Single information row of an empty or unusable clipboard.</summary>
    public static IReadOnlyList<PaletteRow> Empty(PaletteContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        IPaletteTexts texts = context.Texts;
        return
        [
            new PaletteRow(
                PaletteRowKind.Info, texts.NothingToConvert, texts.ClipboardNoAmount,
                null, PaletteActions.None, PaletteActions.V1Menu(texts, false), []),
        ];
    }
}
