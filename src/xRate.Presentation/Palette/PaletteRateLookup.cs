namespace xRate.Presentation.Palette;

/// <summary>
/// Rate of 1 <paramref name="from"/> in <paramref name="to"/>; null when unknown.
/// Seam for phase 7b (fees, custom or historical rates = decorators of this delegate).
/// </summary>
public delegate double? PaletteRateLookup(string from, string to);
