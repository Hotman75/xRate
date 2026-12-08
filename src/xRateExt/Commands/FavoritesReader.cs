using System;
using xRate.Presentation.Palette;

namespace xRateExt.Commands;

/// <summary>
/// Read of the shared favorites used by the optimistic "Remove from favorites": <paramref name="Peek"/> returns the last
/// loaded state from memory only (no file check, no Changed event: safe on the COM thread during Invoke).
/// </summary>
internal sealed record FavoritesReader(Func<PaletteFavoritesState?> Peek);
