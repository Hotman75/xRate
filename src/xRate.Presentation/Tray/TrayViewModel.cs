using System.ComponentModel;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Shell;

namespace xRate.Presentation.Tray;

/// <summary>
/// Icône de la zone de notification : visibilité selon <see cref="ShellCoordinator.IsTrayIconNeeded"/>,
/// infobulle, clic → principale, menu (Open xRate, Compact mode, séparateur, Quit xRate) et choix d'un élément.
/// À appeler sur le thread UI.
/// </summary>
public sealed class TrayViewModel : IDisposable
{
    /// <summary>« Open xRate ».</summary>
    public const int OpenId = 1;

    /// <summary>« Compact mode ».</summary>
    public const int CompactModeId = 2;

    /// <summary>« Quit xRate ».</summary>
    public const int QuitId = 3;

    private readonly ITrayIcon _icon;
    private readonly ITrayMenuPresenter _menu;
    private readonly ShellCoordinator _shell;
    private bool _disposed;

    /// <param name="icon">Icône de notification.</param>
    /// <param name="menu">Affichage du menu ; le choix revient par <see cref="OnMenuItemChosen"/>.</param>
    /// <param name="shell">Coordinateur des fenêtres.</param>
    /// <param name="texts">Textes du menu et de l'infobulle.</param>
    public TrayViewModel(ITrayIcon icon, ITrayMenuPresenter menu, ShellCoordinator shell, IAppTexts texts)
    {
        _icon = icon ?? throw new ArgumentNullException(nameof(icon));
        _menu = menu ?? throw new ArgumentNullException(nameof(menu));
        _shell = shell ?? throw new ArgumentNullException(nameof(shell));
        ArgumentNullException.ThrowIfNull(texts);

        ToolTip = texts.TrayToolTip;
        MenuItems =
        [
            new TrayMenuItem(OpenId, texts.TrayOpen),
            new TrayMenuItem(CompactModeId, texts.CompactMode),
            TrayMenuItem.Separator,
            new TrayMenuItem(QuitId, texts.TrayQuit),
        ];

        _icon.SetToolTip(ToolTip);
        _icon.Activated += OnActivated;
        _icon.MenuRequested += OnMenuRequested;
        _shell.PropertyChanged += OnShellPropertyChanged;
        UpdateVisibility();
    }

    /// <summary>Éléments du menu, dans l'ordre d'affichage.</summary>
    public IReadOnlyList<TrayMenuItem> MenuItems { get; }

    /// <summary>Infobulle de l'icône.</summary>
    public string ToolTip { get; }

    /// <summary>Élément choisi dans le menu ; false pour un identifiant inconnu (menu fermé sans choix : 0).</summary>
    public bool OnMenuItemChosen(int id)
    {
        if (_disposed) return false;
        switch (id)
        {
            case OpenId:
                _shell.ActivateMain();
                return true;
            case CompactModeId:
                _shell.ShowCompactMode();
                return true;
            case QuitId:
                _shell.Quit();
                return true;
            default:
                return false;
        }
    }

    /// <summary>Retire l'icône et cesse de suivre le coordinateur.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _icon.Activated -= OnActivated;
        _icon.MenuRequested -= OnMenuRequested;
        _shell.PropertyChanged -= OnShellPropertyChanged;
        _icon.IsVisible = false;
    }

    private void OnActivated(object? sender, EventArgs e)
    {
        if (!_disposed) _shell.ActivateMain();
    }

    private void OnMenuRequested(object? sender, ScreenPoint at)
    {
        if (!_disposed) _menu.Show(MenuItems, at);
    }

    private void OnShellPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ShellCoordinator.IsTrayIconNeeded)) UpdateVisibility();
    }

    private void UpdateVisibility()
    {
        if (_disposed) return;
        bool needed = _shell.IsTrayIconNeeded;
        if (_icon.IsVisible != needed) _icon.IsVisible = needed;
    }
}
