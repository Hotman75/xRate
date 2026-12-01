namespace xRate.Presentation.Palette.Search;

/// <summary>
/// One search of a palette page: its <paramref name="Generation"/> (results of an older generation are dropped)
/// and the <paramref name="Token"/> cancelled as soon as a newer search starts.
/// </summary>
public readonly record struct PaletteSearchTicket(int Generation, CancellationToken Token);
