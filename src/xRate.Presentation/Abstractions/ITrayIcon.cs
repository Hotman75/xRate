namespace xRate.Presentation.Abstractions;

/// <summary>Icône de la zone de notification.</summary>
public interface ITrayIcon
{
    /// <summary>Affiche ou retire l'icône.</summary>
    bool IsVisible { get; set; }

    /// <summary>Texte de l'infobulle.</summary>
    void SetToolTip(string text);

    /// <summary>Clic (gauche) ou activation au clavier sur l'icône.</summary>
    event EventHandler? Activated;

    /// <summary>Menu contextuel demandé (clic droit, Maj+F10, touche Menu) ; argument : position d'ancrage.</summary>
    event EventHandler<ScreenPoint>? MenuRequested;
}
