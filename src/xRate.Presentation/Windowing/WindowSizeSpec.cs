namespace xRate.Presentation.Windowing;

/// <summary>Tailles d'une fenêtre en pixels logiques (96 ppp) : taille par défaut et minimum.</summary>
public sealed record WindowSizeSpec(int DefaultWidth, int DefaultHeight, int MinWidth, int MinHeight)
{
    /// <summary>
    /// Fenêtre principale pendant la transition v1.1 → v2 : défaut 440×744, minimum 380×500.
    /// (Phase 3 : minimum 360×480.)
    /// </summary>
    public static WindowSizeSpec Main { get; } = new(440, 744, 380, 500);
}
