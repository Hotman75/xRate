using xRate.Core.Settings;

namespace xRate.Presentation.Launch;

/// <summary>Options de lancement (ligne de commande ou variable XRATE_DEMO).</summary>
/// <param name="Demo">Mode démo : données figées, aucune écriture dans les fichiers réels.</param>
/// <param name="Language">Langue d'interface forcée (ex. "fr"), ou null.</param>
/// <param name="Theme">Thème forcé, ou null.</param>
/// <param name="Width">Largeur forcée de la fenêtre (pixels logiques), ou null.</param>
/// <param name="Height">Hauteur forcée de la fenêtre (pixels logiques), ou null.</param>
/// <param name="Screen">Écran de démarrage (démo).</param>
public sealed record LaunchOptions(bool Demo, string? Language, AppTheme? Theme, int? Width, int? Height, DemoScreen Screen)
{
    /// <summary>Lancement normal.</summary>
    public static LaunchOptions Default { get; } = new(false, null, null, null, null, DemoScreen.Main);
}
