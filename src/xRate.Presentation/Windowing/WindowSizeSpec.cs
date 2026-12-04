namespace xRate.Presentation.Windowing;

/// <summary>Tailles d'une fenêtre en pixels logiques (96 ppp) : taille par défaut et minimum.</summary>
public sealed record WindowSizeSpec(int DefaultWidth, int DefaultHeight, int MinWidth, int MinHeight)
{
    /// <summary>
    /// Fenêtre principale (écran v2) : défaut 440×744, minimum 360×450 (RETOURS-TESTS §7 R1 : 480 → 450, pour
    /// qu'une fenêtre ajustée au contenu, graphique replié et peu de lignes, ne soit pas complétée de vide ; 400 était trop
    /// bas : source + 2 lignes + en-tête du graphe + pied ne tenaient plus, le graphe sortait de la fenêtre).
    /// </summary>
    public static WindowSizeSpec Main { get; } = new(440, 744, 360, 450);

    /// <summary>
    /// Fenêtre compacte (R5) : largeur fixe 300 ; hauteur selon le nombre de devises (<see cref="CompactLayout"/>),
    /// défaut 3 lignes (186), minimum saisie + 1 ligne (118).
    /// </summary>
    public static WindowSizeSpec Compact { get; } = new(
        CompactLayout.Width, CompactLayout.HeightFor(CompactLayout.DefaultVisibleRows),
        CompactLayout.Width, CompactLayout.HeightFor(1));
}
