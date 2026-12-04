using System.ComponentModel;
using System.Globalization;
using xRate.Core.Helpers;
using xRate.Core.Services;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Board;
using xRate.Presentation.Shell;

namespace xRate.Presentation.Tray;

/// <summary>
/// Notification area icon: visibility according to <see cref="ShellCoordinator.IsTrayIconNeeded"/>,
/// tooltip, click -> main window, menu (Open xRate, Compact mode, separator, Quit xRate) and choice of an item.
/// With the board overload: live tooltip (<see cref="TrayToolTipBuilder"/>, updated when it
/// changes) and, with an <see cref="ITrayPopup"/> window, a "Quick convert" entry anchored at the last right click.
/// Call on the UI thread.
/// </summary>
public sealed class TrayViewModel : IDisposable
{
    /// <summary>"Open xRate".</summary>
    public const int OpenId = 1;

    /// <summary>"Compact mode".</summary>
    public const int CompactModeId = 2;

    /// <summary>"Quit xRate".</summary>
    public const int QuitId = 3;

    /// <summary>"Quick convert" (menu entry with the overload that receives an <see cref="ITrayPopup"/>).</summary>
    public const int QuickConvertId = 4;

    private readonly ITrayIcon _icon;
    private readonly ITrayMenuPresenter _menu;
    private readonly ShellCoordinator _shell;
    private readonly IAppTexts _texts;
    private readonly IBoardController? _board;
    private readonly IRatesService? _rates;
    private readonly IUiDispatcher? _dispatcher;
    private readonly ITrayPopup? _popup;
    private readonly Func<CultureInfo> _culture = () => UserCulture.Current;
    private ScreenPoint _anchor;
    private bool _disposed;

    /// <param name="icon">Notification icon.</param>
    /// <param name="menu">Menu display; the choice comes back through <see cref="OnMenuItemChosen"/>.</param>
    /// <param name="shell">Window coordinator.</param>
    /// <param name="texts">Menu and tooltip texts.</param>
    public TrayViewModel(ITrayIcon icon, ITrayMenuPresenter menu, ShellCoordinator shell, IAppTexts texts)
    {
        _icon = icon ?? throw new ArgumentNullException(nameof(icon));
        _menu = menu ?? throw new ArgumentNullException(nameof(menu));
        _shell = shell ?? throw new ArgumentNullException(nameof(shell));
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));

        ToolTip = texts.TrayToolTip;
        MenuItems = BuildMenu(texts, withQuickConvert: false);

        _icon.SetToolTip(ToolTip);
        _icon.Activated += OnActivated;
        _icon.MenuRequested += OnMenuRequested;
        _shell.PropertyChanged += OnShellPropertyChanged;
        UpdateVisibility();
    }

    /// <summary>
    /// Live tooltip (board rates, rates date, offline) and, if <paramref name="popup"/> is
    /// provided, a "Quick convert" entry (Open xRate / Compact mode / Quick convert / separator / Quit xRate).
    /// </summary>
    /// <param name="icon">Notification icon.</param>
    /// <param name="menu">Menu display.</param>
    /// <param name="shell">Window coordinator.</param>
    /// <param name="texts">Textes.</param>
    /// <param name="board">Shared board (displayed rates, fees included).</param>
    /// <param name="rates">Sync state (rates date, offline).</param>
    /// <param name="dispatcher">UI thread (the sync state may change elsewhere).</param>
    /// <param name="popup">Quick convert window; null = no entry.</param>
    /// <param name="culture">Culture of numbers and dates; null = <see cref="UserCulture.Current"/>.</param>
    public TrayViewModel(
        ITrayIcon icon,
        ITrayMenuPresenter menu,
        ShellCoordinator shell,
        IAppTexts texts,
        IBoardController board,
        IRatesService rates,
        IUiDispatcher dispatcher,
        ITrayPopup? popup = null,
        Func<CultureInfo>? culture = null)
        : this(icon, menu, shell, texts)
    {
        _board = board ?? throw new ArgumentNullException(nameof(board));
        _rates = rates ?? throw new ArgumentNullException(nameof(rates));
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _popup = popup;
        if (culture is not null) _culture = culture;
        if (popup is not null) MenuItems = BuildMenu(texts, withQuickConvert: true);

        _board.StateChanged += OnBoardStateChanged;
        _rates.SyncStateChanged += OnSyncStateChanged;
        UpdateToolTip();
    }

    /// <summary>Menu items, in display order.</summary>
    public IReadOnlyList<TrayMenuItem> MenuItems { get; }

    /// <summary>Icon tooltip ("xRate"; live with the board overload).</summary>
    public string ToolTip { get; private set; }

    /// <summary>Item chosen in the menu; false for an unknown identifier (menu closed without a choice: 0).</summary>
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
            case QuickConvertId when _popup is not null:
                _popup.Show(_anchor);
                return true;
            default:
                return false;
        }
    }

    /// <summary>Removes the icon and stops following the coordinator.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _icon.Activated -= OnActivated;
        _icon.MenuRequested -= OnMenuRequested;
        _shell.PropertyChanged -= OnShellPropertyChanged;
        if (_board is not null) _board.StateChanged -= OnBoardStateChanged;
        if (_rates is not null) _rates.SyncStateChanged -= OnSyncStateChanged;
        _popup?.Hide();
        _icon.IsVisible = false;
    }

    private static TrayMenuItem[] BuildMenu(IAppTexts texts, bool withQuickConvert) => withQuickConvert
        ?
        [
            new TrayMenuItem(OpenId, texts.TrayOpen),
            new TrayMenuItem(CompactModeId, texts.CompactMode),
            new TrayMenuItem(QuickConvertId, texts.QuickConvert),
            TrayMenuItem.Separator,
            new TrayMenuItem(QuitId, texts.TrayQuit),
        ]
        :
        [
            new TrayMenuItem(OpenId, texts.TrayOpen),
            new TrayMenuItem(CompactModeId, texts.CompactMode),
            TrayMenuItem.Separator,
            new TrayMenuItem(QuitId, texts.TrayQuit),
        ];

    private void OnBoardStateChanged(object? sender, EventArgs e) => UpdateToolTip();

    private void OnSyncStateChanged(object? sender, EventArgs e)
    {
        if (_dispatcher is null || _dispatcher.HasThreadAccess) UpdateToolTip();
        else _dispatcher.Post(UpdateToolTip);
    }

    /// <summary>Recomputes the tooltip; only pushes it to the icon if it changed.</summary>
    private void UpdateToolTip()
    {
        if (_disposed || _board is null || _rates is null) return;
        string text = TrayToolTipBuilder.Build(_board.State, _rates.LastSyncStatus, _rates.RatesDate, _texts, _culture());
        if (text == ToolTip) return;
        ToolTip = text;
        _icon.SetToolTip(text);
    }

    private void OnActivated(object? sender, EventArgs e)
    {
        if (!_disposed) _shell.ActivateMain();
    }

    private void OnMenuRequested(object? sender, ScreenPoint at)
    {
        if (_disposed) return;
        _anchor = at;
        _menu.Show(MenuItems, at);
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
