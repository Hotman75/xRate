namespace xRate.Presentation.Palette.Details;

/// <summary>Link of the Details pane: <paramref name="Text"/> opening <paramref name="Uri"/> (<c>xrate://pair?…</c>).</summary>
public sealed record PaletteDetailsLink(string Text, Uri Uri);
