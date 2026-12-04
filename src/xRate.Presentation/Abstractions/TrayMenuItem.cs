namespace xRate.Presentation.Abstractions;

/// <summary>Élément du menu de l'icône de notification.</summary>
/// <param name="Id">Identifiant renvoyé par <see cref="ITrayMenuPresenter.Show"/> (ignoré pour un séparateur).</param>
/// <param name="Text">Texte affiché (vide pour un séparateur).</param>
/// <param name="IsEnabled">Élément actif.</param>
/// <param name="IsSeparator">Séparateur.</param>
public sealed record TrayMenuItem(int Id, string Text, bool IsEnabled = true, bool IsSeparator = false)
{
    /// <summary>Séparateur.</summary>
    public static TrayMenuItem Separator { get; } = new(0, string.Empty, false, true);
}
