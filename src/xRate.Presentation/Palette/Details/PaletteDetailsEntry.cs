namespace xRate.Presentation.Palette.Details;

/// <summary>
/// One metadata line of the Details pane: <paramref name="Key"/> with a text <paramref name="Value"/>
/// (<see cref="PaletteDetailsEntryKind.Text"/>), tags (<see cref="PaletteDetailsEntryKind.Tags"/>) or nothing
/// (<see cref="PaletteDetailsEntryKind.Separator"/>, <paramref name="Key"/> as optional title).
/// </summary>
public sealed record PaletteDetailsEntry(PaletteDetailsEntryKind Kind, string Key, string Value, IReadOnlyList<PaletteTag> Tags)
{
    /// <summary>Key and text value.</summary>
    public static PaletteDetailsEntry Text(string key, string value) => new(PaletteDetailsEntryKind.Text, key, value, []);

    /// <summary>Key and tags.</summary>
    public static PaletteDetailsEntry WithTags(string key, IReadOnlyList<PaletteTag> tags) =>
        new(PaletteDetailsEntryKind.Tags, key, string.Empty, tags);

    /// <summary>Separator, titled by <paramref name="title"/> when not empty.</summary>
    public static PaletteDetailsEntry Separator(string title = "") => new(PaletteDetailsEntryKind.Separator, title, string.Empty, []);
}
