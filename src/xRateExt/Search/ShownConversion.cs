using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Search;

namespace xRateExt.Search;

/// <summary>
/// Conversion currently shown by the main page, kept to redraw it when the sync state or the favorites change
/// (v1 <c>FinalLayoutState</c>). <paramref name="RefreshPending"/>: shown from a stale cache while the rates are
/// refreshed in the background (the "Cached … · updating…" tag is kept on redraws while the rates stay stale).
/// </summary>
internal sealed record ShownConversion(
    int Generation, PaletteIntent Intent, PaletteContext Context, PaletteRateSet Rates, bool RefreshPending = false);
