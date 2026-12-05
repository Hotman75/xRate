using System;
using xRate.Presentation.Palette;

namespace xRateExt.Commands;

/// <summary>
/// Reads of the shared favorites used by the optimistic "Remove from favorites": <paramref name="Peek"/> from memory
/// (safe on the COM thread, checked before the toast), <paramref name="Latest"/> from the file (background work only:
/// placement of an "Undo").
/// </summary>
internal sealed record FavoritesReader(Func<PaletteFavoritesState> Peek, Func<PaletteFavoritesState> Latest);
