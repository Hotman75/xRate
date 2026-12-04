namespace xRate.Presentation.Windowing;

/// <summary>
/// Hauteurs de la fenêtre compacte (docs/v2/RETOURS-TESTS.md §7 R5 : liste verticale, au plus 6 lignes visibles,
/// défilement au-delà, largeur fixe). Pixels logiques ; doivent rester alignées sur CompactView.xaml
/// (barre 32, ligne de saisie 44, lignes 34, marges de la liste 2 + 6) et CompactRow.xaml (hauteur 34).
/// </summary>
public static class CompactLayout
{
    /// <summary>Largeur fixe de la fenêtre.</summary>
    public const int Width = 300;

    /// <summary>Barre du haut (zone de déplacement, épingle, agrandir, fermer).</summary>
    public const int BarHeight = 32;

    /// <summary>Ligne de saisie du montant source.</summary>
    public const int InputHeight = 44;

    /// <summary>Une ligne de devise (aussi la place de l'état vide ou de l'erreur de saisie).</summary>
    public const int RowHeight = 34;

    /// <summary>Marges verticales de la liste (2 en haut, 6 en bas).</summary>
    public const int ListPadding = 8;

    /// <summary>Lignes visibles au plus ; la liste défile au-delà.</summary>
    public const int MaxVisibleRows = 6;

    /// <summary>Lignes réservées par défaut avant de connaître la liste (ancienne valeur par défaut de Compact.RowCount).</summary>
    public const int DefaultVisibleRows = 3;

    /// <summary>Nombre de lignes visibles pour <paramref name="rowCount"/> devises : 1 à <see cref="MaxVisibleRows"/>.</summary>
    public static int VisibleRows(int rowCount) => Math.Clamp(rowCount, 1, MaxVisibleRows);

    /// <summary>Lignes réservées au message d'erreur de saisie (2 lignes de texte et sa marge, ~38 px).</summary>
    public const int ErrorRows = 2;

    /// <summary>
    /// Nombre de lignes visibles pour <paramref name="rowCount"/> devises ; au moins <see cref="ErrorRows"/> quand le
    /// message d'erreur remplace la liste (<paramref name="hasError"/>), pour qu'il ne soit pas rogné avec une seule devise.
    /// </summary>
    public static int VisibleRows(int rowCount, bool hasError) =>
        hasError ? Math.Max(VisibleRows(rowCount), ErrorRows) : VisibleRows(rowCount);

    /// <summary>Hauteur logique de la fenêtre pour <paramref name="rowCount"/> devises (bornée à 1–6 lignes visibles).</summary>
    public static int HeightFor(int rowCount) => BarHeight + InputHeight + ListPadding + VisibleRows(rowCount) * RowHeight;

    /// <summary>
    /// Ordonnée du haut de la fenêtre gardée dans la zone de travail après un agrandissement : le coin haut-gauche ne
    /// bouge pas, sauf si le bas dépasserait la zone (la fenêtre remonte alors, sans passer au-dessus du haut).
    /// Pixels physiques.
    /// </summary>
    public static int KeepBottomInside(int top, int height, ScreenRect workArea)
    {
        if (workArea.IsEmpty) return top;
        if (top + height <= workArea.Bottom) return top;
        return Math.Max(workArea.Y, workArea.Bottom - height);
    }
}
