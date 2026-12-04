using xRate.Core.Settings;

namespace xRate.Presentation.Windowing;

/// <summary>
/// Calcul pur du placement initial d'une fenêtre (pixels physiques), sans dépendance à WinUI.
/// Restaure le placement enregistré s'il touche encore un écran (taille bornée, fenêtre ramenée
/// entièrement dans la zone de travail), sinon centre la taille par défaut sur l'écran principal.
/// </summary>
public static class PlacementCalculator
{
    /// <summary>
    /// Placement à appliquer.
    /// </summary>
    /// <param name="saved">Placement enregistré (pixels physiques) ou null.</param>
    /// <param name="workAreas">Zones de travail de tous les écrans (hors barre des tâches).</param>
    /// <param name="primaryWorkArea">Zone de travail de l'écran principal.</param>
    /// <param name="scale">Facteur d'échelle (ppp / 96) de la fenêtre, pour convertir <paramref name="spec"/>.</param>
    /// <param name="spec">Tailles par défaut et minimales en pixels logiques.</param>
    public static ScreenRect Compute(
        WindowPlacement? saved,
        IReadOnlyList<ScreenRect> workAreas,
        ScreenRect primaryWorkArea,
        double scale,
        WindowSizeSpec spec)
    {
        ArgumentNullException.ThrowIfNull(workAreas);
        ArgumentNullException.ThrowIfNull(spec);
        scale = NormalizeScale(scale);

        if (saved is not null && TryRestore(ScreenRect.FromPlacement(saved), workAreas, scale, spec, out var restored))
            return restored;

        return CenteredDefault(primaryWorkArea, scale, spec);
    }

    /// <summary>Marge par défaut (pixels logiques) de l'ancre haut-droite.</summary>
    public const int DefaultMarginLogical = 16;

    /// <summary>
    /// Comme <see cref="Compute(WindowPlacement?, IReadOnlyList{ScreenRect}, ScreenRect, double, WindowSizeSpec)"/>,
    /// mais la position par défaut suit <paramref name="anchor"/> (ex. haut-droite pour la fenêtre compacte).
    /// </summary>
    /// <param name="anchor">Position par défaut quand le placement enregistré est absent ou hors écran.</param>
    /// <param name="marginLogical">Marge en pixels logiques par rapport aux bords (ancre <see cref="PlacementAnchor.TopRight"/>).</param>
    public static ScreenRect Compute(
        WindowPlacement? saved,
        IReadOnlyList<ScreenRect> workAreas,
        ScreenRect primaryWorkArea,
        double scale,
        WindowSizeSpec spec,
        PlacementAnchor anchor,
        int marginLogical = DefaultMarginLogical)
    {
        ArgumentNullException.ThrowIfNull(workAreas);
        ArgumentNullException.ThrowIfNull(spec);
        scale = NormalizeScale(scale);

        if (saved is not null && TryRestore(ScreenRect.FromPlacement(saved), workAreas, scale, spec, out var restored))
            return restored;

        return AnchoredDefault(primaryWorkArea, scale, spec, anchor, marginLogical);
    }

    /// <summary>
    /// Taille par défaut (bornée à la zone de travail) placée selon <paramref name="anchor"/> dans <paramref name="workArea"/>.
    /// La marge est réduite si la fenêtre ne tient pas avec elle.
    /// </summary>
    public static ScreenRect AnchoredDefault(
        ScreenRect workArea,
        double scale,
        WindowSizeSpec spec,
        PlacementAnchor anchor,
        int marginLogical = DefaultMarginLogical)
    {
        var centered = CenteredDefault(workArea, scale, spec);
        if (anchor == PlacementAnchor.Center || workArea.IsEmpty) return centered;

        int margin = Scale(Math.Max(0, marginLogical), NormalizeScale(scale));
        int marginX = Math.Min(margin, (workArea.Width - centered.Width) / 2);
        int marginY = Math.Min(margin, (workArea.Height - centered.Height) / 2);
        return new ScreenRect(
            workArea.Right - marginX - centered.Width,
            workArea.Y + marginY,
            centered.Width,
            centered.Height);
    }

    /// <summary>
    /// Recadre un placement enregistré : ramené entièrement sur l'écran qu'il touche le plus (taille bornée),
    /// ou null s'il ne touche plus aucun écran.
    /// </summary>
    public static ScreenRect? Restore(WindowPlacement saved, IReadOnlyList<ScreenRect> workAreas, double scale, WindowSizeSpec spec)
    {
        ArgumentNullException.ThrowIfNull(saved);
        ArgumentNullException.ThrowIfNull(workAreas);
        ArgumentNullException.ThrowIfNull(spec);
        return TryRestore(ScreenRect.FromPlacement(saved), workAreas, NormalizeScale(scale), spec, out var result)
            ? result
            : null;
    }

    /// <summary>Taille par défaut (bornée à la zone de travail), centrée dans <paramref name="workArea"/>.</summary>
    public static ScreenRect CenteredDefault(ScreenRect workArea, double scale, WindowSizeSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);
        scale = NormalizeScale(scale);

        int width = Scale(spec.DefaultWidth, scale);
        int height = Scale(spec.DefaultHeight, scale);
        if (workArea.IsEmpty) return new ScreenRect(0, 0, width, height);

        width = Math.Min(width, workArea.Width);
        height = Math.Min(height, workArea.Height);
        return new ScreenRect(
            workArea.X + (workArea.Width - width) / 2,
            workArea.Y + (workArea.Height - height) / 2,
            width,
            height);
    }

    /// <summary>Taille minimale en pixels physiques pour <paramref name="scale"/>.</summary>
    public static (int Width, int Height) MinimumSize(double scale, WindowSizeSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);
        scale = NormalizeScale(scale);
        return (Scale(spec.MinWidth, scale), Scale(spec.MinHeight, scale));
    }

    private static bool TryRestore(
        ScreenRect saved,
        IReadOnlyList<ScreenRect> workAreas,
        double scale,
        WindowSizeSpec spec,
        out ScreenRect result)
    {
        result = default;
        if (saved.IsEmpty) return false;

        // Écran qui contient la plus grande part de la fenêtre ; aucun → écran débranché.
        ScreenRect target = default;
        long best = 0;
        foreach (var area in workAreas)
        {
            if (area.IsEmpty) continue;
            long overlap = saved.IntersectionArea(area);
            if (overlap > best)
            {
                best = overlap;
                target = area;
            }
        }
        if (best == 0) return false;

        var (minWidth, minHeight) = MinimumSize(scale, spec);
        int width = Clamp(saved.Width, minWidth, target.Width);
        int height = Clamp(saved.Height, minHeight, target.Height);
        int x = Math.Clamp(saved.X, target.X, target.Right - width);
        int y = Math.Clamp(saved.Y, target.Y, target.Bottom - height);

        result = new ScreenRect(x, y, width, height);
        return true;
    }

    /// <summary>Borne <paramref name="value"/> ; le maximum (taille de l'écran) l'emporte sur le minimum.</summary>
    private static int Clamp(int value, int min, int max) => Math.Min(Math.Max(value, min), max);

    private static int Scale(int logical, double scale) => (int)Math.Round(logical * scale, MidpointRounding.AwayFromZero);

    private static double NormalizeScale(double scale) =>
        double.IsFinite(scale) && scale > 0 ? scale : 1.0;
}
