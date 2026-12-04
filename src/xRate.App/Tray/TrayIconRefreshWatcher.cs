using System;
using System.Runtime.InteropServices;
using xRate.App.Interop;

namespace xRate.App.Tray;

/// <summary>
/// Demande le rechargement de l'icône de notification quand le thème de la barre change (WM_SETTINGCHANGE
/// « ImmersiveColorSet ») ou que l'échelle d'affichage change (WM_DPICHANGED, WM_DISPLAYCHANGE), messages reçus
/// par la <see cref="HiddenWindow"/> (fenêtre de premier niveau : elle reçoit les diffusions).
/// </summary>
public sealed class TrayIconRefreshWatcher : IDisposable
{
    private const uint WM_SETTINGCHANGE = 0x001A;
    private const uint WM_DISPLAYCHANGE = 0x007E;
    private const uint WM_DPICHANGED = 0x02E0;
    private const string ImmersiveColorSet = "ImmersiveColorSet";

    private readonly HiddenWindow _window;
    private readonly Action _refresh;
    private bool _disposed;

    public TrayIconRefreshWatcher(HiddenWindow window, Action refresh)
    {
        _window = window ?? throw new ArgumentNullException(nameof(window));
        _refresh = refresh ?? throw new ArgumentNullException(nameof(refresh));
        _window.MessageReceived += OnMessage;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _window.MessageReceived -= OnMessage;
    }

    private void OnMessage(object? sender, HiddenWindowMessageEventArgs e)
    {
        if (_disposed) return;
        bool refresh = e.Message switch
        {
            WM_SETTINGCHANGE => e.LParam != 0
                && string.Equals(Marshal.PtrToStringUni(e.LParam), ImmersiveColorSet, StringComparison.Ordinal),
            WM_DPICHANGED or WM_DISPLAYCHANGE => true,
            _ => false,
        };
        if (refresh) _refresh();
    }
}
