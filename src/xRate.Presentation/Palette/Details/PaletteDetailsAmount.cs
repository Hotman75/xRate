namespace xRate.Presentation.Palette.Details;

/// <summary>Cell pair of the amounts table of the Details pane: <paramref name="Amount"/> ("1,000") and its <paramref name="Converted"/> value ("1,083.40").</summary>
public sealed record PaletteDetailsAmount(string Amount, string Converted);
