namespace xRate.Presentation.Abstractions;

/// <summary>Affiche le menu de l'icône de notification (menu natif aujourd'hui, fenêtre XAML possible plus tard).</summary>
public interface ITrayMenuPresenter
{
    /// <summary>Affiche <paramref name="items"/> à <paramref name="at"/> ; le choix est remonté par l'implémentation.</summary>
    void Show(IReadOnlyList<TrayMenuItem> items, ScreenPoint at);
}
