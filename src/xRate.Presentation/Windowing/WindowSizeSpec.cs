namespace xRate.Presentation.Windowing;

/// <summary>Tailles d'une fenêtre en pixels logiques (96 ppp) : taille par défaut et minimum.</summary>
public sealed record WindowSizeSpec(int DefaultWidth, int DefaultHeight, int MinWidth, int MinHeight)
{
    /// <summary>Fenêtre principale (écran v2) : défaut 440×744, minimum 360×480.</summary>
    public static WindowSizeSpec Main { get; } = new(440, 744, 360, 480);

    /// <summary>Fenêtre compacte (phase 4) : taille fixe 300×140.</summary>
    public static WindowSizeSpec Compact { get; } = new(300, 140, 300, 140);
}
