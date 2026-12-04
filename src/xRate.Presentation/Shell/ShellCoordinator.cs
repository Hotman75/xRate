using CommunityToolkit.Mvvm.ComponentModel;
using xRate.Core.Settings;
using xRate.Presentation.Abstractions;

namespace xRate.Presentation.Shell;

/// <summary>
/// Cycle de vie des fenêtres (tableau §2 de PHASE4-5) : bascule principale / compacte, raccourci global,
/// X d'une fenêtre (masquer ≠ fermer), activation venue d'ailleurs, sortie ; et besoin de l'icône de notification
/// (<see cref="IsTrayIconNeeded"/> : <c>StayInTray</c> ou aucune fenêtre visible, jamais en démo).
/// Logique pure sur <see cref="IShellWindows"/> ; à appeler sur le thread UI.
/// </summary>
public sealed partial class ShellCoordinator : ObservableObject, IDisposable
{
    private readonly IShellWindows _windows;
    private readonly IPreferencesService _preferences;
    private readonly IUiDispatcher _dispatcher;
    private readonly Func<bool> _isTrayAvailable;
    private bool _disposed;

    /// <param name="windows">Fenêtres de l'application.</param>
    /// <param name="preferences">Préférences (<see cref="AppPreferences.StayInTray"/>, relue à chaque décision).</param>
    /// <param name="dispatcher">Thread UI (les changements de préférences peuvent arriver d'ailleurs).</param>
    /// <param name="demoMode">Mode démo : jamais d'icône, sortie à la fermeture de la dernière fenêtre.</param>
    /// <param name="isTrayAvailable">Icône réellement présente dans la zone de notification (null : toujours vrai).
    /// Indisponible : <c>StayInTray</c> est ignoré à la fermeture, pour ne jamais laisser de processus fantôme.</param>
    public ShellCoordinator(
        IShellWindows windows,
        IPreferencesService preferences,
        IUiDispatcher dispatcher,
        bool demoMode = false,
        Func<bool>? isTrayAvailable = null)
    {
        _windows = windows ?? throw new ArgumentNullException(nameof(windows));
        _preferences = preferences ?? throw new ArgumentNullException(nameof(preferences));
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        IsDemoMode = demoMode;
        _isTrayAvailable = isTrayAvailable ?? (() => true);

        IsTrayIconNeeded = ComputeTrayIconNeeded();
        _preferences.Changed += OnPreferencesChanged;
    }

    /// <summary>Mode démo (ni icône, ni raccourci).</summary>
    public bool IsDemoMode { get; }

    /// <summary>True après <see cref="Quit"/> ou une sortie par fermeture : plus aucune commande n'a d'effet.</summary>
    public bool HasExited { get; private set; }

    /// <summary>Icône de notification nécessaire : <c>StayInTray</c> ou aucune fenêtre visible ; toujours false en démo.</summary>
    [ObservableProperty]
    public partial bool IsTrayIconNeeded { get; private set; }

    /// <summary>Bouton « Compact mode » (principale, menu de l'icône) : masque la principale, affiche la compacte.</summary>
    public void ShowCompactMode()
    {
        if (!CanAct()) return;
        if (_windows.IsMainVisible) _windows.HideMain();
        _windows.ShowCompact();
        Refresh();
    }

    /// <summary>Bouton « Agrandir » de la compacte : masque la compacte, affiche la principale.</summary>
    public void Expand()
    {
        if (!CanAct()) return;
        if (_windows.IsCompactVisible) _windows.HideCompact();
        _windows.ShowMain();
        Refresh();
    }

    /// <summary>Raccourci global : affiche la compacte, ou la masque si elle est visible (la principale n'est pas touchée).</summary>
    public void ToggleCompact()
    {
        if (!CanAct()) return;
        if (_windows.IsCompactVisible) _windows.HideCompact();
        else _windows.ShowCompact();
        Refresh();
    }

    /// <summary>
    /// X de <paramref name="window"/> : la masque ; sortie si plus aucune fenêtre n'est visible et que
    /// <c>StayInTray</c> est désactivé (toujours en démo : pas d'icône, jamais de processus fantôme).
    /// </summary>
    /// <returns>True si l'application sort.</returns>
    public bool CloseWindow(ShellWindow window)
    {
        if (!CanAct()) return false;
        if (window == ShellWindow.Main)
        {
            if (_windows.IsMainVisible) _windows.HideMain();
        }
        else if (_windows.IsCompactVisible)
        {
            _windows.HideCompact();
        }

        if (!AnyWindowVisible() && (IsDemoMode || !StayInTray || !IsTrayAvailable()))
        {
            Quit();
            return true;
        }

        Refresh();
        return false;
    }

    /// <summary>Seconde instance, lien <c>xrate://</c>, clic sur l'icône, « Open xRate » : affiche et active la principale.</summary>
    public void ActivateMain()
    {
        if (!CanAct()) return;
        _windows.ShowMain();
        Refresh();
    }

    /// <summary>« Quit xRate » : sortie unique (<see cref="IShellWindows.Exit"/>), une seule fois.</summary>
    public void Quit()
    {
        if (_disposed || HasExited) return;
        HasExited = true;
        IsTrayIconNeeded = false;
        _windows.Exit();
    }

    /// <summary>Recalcule <see cref="IsTrayIconNeeded"/> (visibilité changée hors du coordinateur).</summary>
    public void Refresh()
    {
        if (_disposed || HasExited) return;
        IsTrayIconNeeded = ComputeTrayIconNeeded();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _preferences.Changed -= OnPreferencesChanged;
    }

    private bool StayInTray => _preferences.Current.StayInTray;

    private bool CanAct() => !_disposed && !HasExited;

    private bool IsTrayAvailable()
    {
        try
        {
            return _isTrayAvailable();
        }
        catch (Exception)
        {
            return false;
        }
    }

    private bool AnyWindowVisible() => _windows.IsMainVisible || _windows.IsCompactVisible;

    private bool ComputeTrayIconNeeded() => !IsDemoMode && (StayInTray || !AnyWindowVisible());

    private void OnPreferencesChanged(object? sender, EventArgs e)
    {
        if (_dispatcher.HasThreadAccess) Refresh();
        else _dispatcher.Post(Refresh);
    }
}
