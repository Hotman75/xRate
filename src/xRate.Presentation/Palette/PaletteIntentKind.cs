namespace xRate.Presentation.Palette;

/// <summary>What a palette query asks for.</summary>
public enum PaletteIntentKind
{
    /// <summary>Empty or blank query: home rows.</summary>
    Empty,

    /// <summary>A conversion (<see cref="PaletteIntent.Query"/> set).</summary>
    Convert,

    /// <summary>The query cannot be read (<see cref="PaletteIntent.Error"/> set).</summary>
    Error
}
