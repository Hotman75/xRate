namespace xRate.Presentation.Palette.Details;

/// <summary>
/// Row of the trend table of the Details pane: window <paramref name="Label"/> ("7d"), <paramref name="Low"/> and
/// <paramref name="High"/> rates, and the <paramref name="Change"/> over the window ("▲ 0.42%"; null when unknown).
/// </summary>
public sealed record PaletteDetailsTrend(string Label, string Low, string High, PaletteTag? Change);
