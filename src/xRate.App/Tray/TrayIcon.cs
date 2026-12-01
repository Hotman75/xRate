using System;
using System.Runtime.InteropServices;
using xRate.App.Interop;
using xRate.Presentation.Abstractions;

namespace xRate.App.Tray;

/// <summary>
/// <see cref="ITrayIcon"/> par Shell_NotifyIconW (NOTIFYICON_VERSION_4), identifiée par hWnd + uID (pas de GUID :
/// un GUID lie l'icône au chemin de l'exécutable, fragile avec MSIX). Messages reçus sur la <see cref="HiddenWindow"/>,
/// donc sur le thread UI. Ré-ajoutée sur « TaskbarCreated » (redémarrage d'explorer) si elle est visible.
/// L'icône (HICON) n'appartient pas à cette classe : voir <see cref="TrayIconImage"/>.
/// Thread UI uniquement.
/// </summary>
public sealed class TrayIcon : ITrayIcon, IDisposable
{
    /// <summary>Message de rappel de l'icône (WM_APP + 1).</summary>
    public const uint CallbackMessage = 0x8000 + 1;

    private const uint NIM_ADD = 0x0, NIM_MODIFY = 0x1, NIM_DELETE = 0x2, NIM_SETVERSION = 0x4;
    private const uint NIF_MESSAGE = 0x1, NIF_ICON = 0x2, NIF_TIP = 0x4, NIF_SHOWTIP = 0x80;
    private const uint NOTIFYICON_VERSION_4 = 4;

    private const uint NIN_SELECT = 0x0400;
    private const uint NIN_KEYSELECT = 0x0401;
    private const uint WM_CONTEXTMENU = 0x007B;

    private readonly HiddenWindow _window;
    private readonly uint _id;
    private readonly uint _taskbarCreatedMessage;
    private nint _icon;
    private string _toolTip = "xRate";
    private bool _visible;
    private bool _added;
    private bool _disposed;

    /// <param name="window">Fenêtre cachée qui reçoit les messages de l'icône.</param>
    /// <param name="iconHandle">HICON affiché (non possédé, à libérer par l'appelant après <see cref="Dispose"/>).</param>
    /// <param name="id">Identifiant de l'icône pour cette fenêtre.</param>
    public TrayIcon(HiddenWindow window, nint iconHandle, uint id = 1)
    {
        _window = window ?? throw new ArgumentNullException(nameof(window));
        _icon = iconHandle;
        _id = id;
        _taskbarCreatedMessage = RegisterWindowMessageW("TaskbarCreated");
        _window.MessageReceived += OnMessage;
    }

    public event EventHandler? Activated;

    public event EventHandler<ScreenPoint>? MenuRequested;

    /// <summary>
    /// État souhaité. Si l'ajout échoue (barre des tâches absente au démarrage), l'icône sera ajoutée à la
    /// prochaine diffusion « TaskbarCreated ».
    /// </summary>
    public bool IsVisible
    {
        get => _visible;
        set
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_visible == value) return;
            _visible = value;
            if (value) Add();
            else Remove();
        }
    }

    /// <summary>True when the icon is really in the notification area (NIM_ADD succeeded, not removed since).</summary>
    public bool IsAdded => _added && !_disposed;

    public void SetToolTip(string text)
    {
        _toolTip = text ?? string.Empty;
        if (!_added) return;
        var data = NotifyIconData.Create(_window.Handle, _id);
        data.uFlags = NIF_TIP | NIF_SHOWTIP;
        NotifyIconData.Write(data.szTip, _toolTip);
        Shell_NotifyIconW(NIM_MODIFY, ref data);
    }

    /// <summary>Remplace l'icône affichée (changement de ppp ou de thème). HICON non possédé.</summary>
    public void SetIcon(nint iconHandle)
    {
        _icon = iconHandle;
        if (!_added) return;
        var data = NotifyIconData.Create(_window.Handle, _id);
        data.uFlags = NIF_ICON;
        data.hIcon = _icon;
        Shell_NotifyIconW(NIM_MODIFY, ref data);
    }

    /// <summary>Retire l'icône (NIM_DELETE) et se désabonne de la fenêtre. À appeler avant de libérer la fenêtre.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        Remove();
        _visible = false;
        _window.MessageReceived -= OnMessage;
        Activated = null;
        MenuRequested = null;
        _disposed = true;
    }

    private void Add()
    {
        if (_window.Handle == 0) return;

        var data = NotifyIconData.Create(_window.Handle, _id);
        data.uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP | NIF_SHOWTIP;
        data.uCallbackMessage = CallbackMessage;
        data.hIcon = _icon;
        NotifyIconData.Write(data.szTip, _toolTip);

        _added = Shell_NotifyIconW(NIM_ADD, ref data);
        if (!_added) return;

        data.uTimeoutOrVersion = NOTIFYICON_VERSION_4;
        Shell_NotifyIconW(NIM_SETVERSION, ref data);
    }

    private void Remove()
    {
        if (!_added) return;
        var data = NotifyIconData.Create(_window.Handle, _id);
        Shell_NotifyIconW(NIM_DELETE, ref data);
        _added = false;
    }

    private void OnMessage(object? sender, HiddenWindowMessageEventArgs e)
    {
        if (e.Message == _taskbarCreatedMessage && _taskbarCreatedMessage != 0)
        {
            // Explorer redémarré : l'ancienne icône a disparu avec lui.
            _added = false;
            if (_visible) Add();
            return; // message diffusé : on laisse DefWindowProc
        }

        if (e.Message != CallbackMessage) return;

        // Version 4 : LOWORD(lParam) = événement, HIWORD(lParam) = uID, wParam = point d'ancrage (x, y) écran.
        uint notification = (uint)(e.LParam & 0xFFFF);
        uint iconId = (uint)((e.LParam >> 16) & 0xFFFF);
        if (iconId != _id) return;

        e.Handled = true;
        switch (notification)
        {
            // Un clic gauche envoie WM_LBUTTONDOWN, WM_LBUTTONUP puis NIN_SELECT : on ne réagit qu'à NIN_SELECT
            // pour ne pas lever Activated deux fois. NIN_KEYSELECT = Espace / Entrée au clavier.
            case NIN_SELECT:
            case NIN_KEYSELECT:
                Activated?.Invoke(this, EventArgs.Empty);
                break;

            case WM_CONTEXTMENU:
                int x = unchecked((short)(e.WParam & 0xFFFF));
                int y = unchecked((short)((e.WParam >> 16) & 0xFFFF));
                MenuRequested?.Invoke(this, new ScreenPoint(x, y));
                break;
        }
    }

    [DllImport("shell32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Shell_NotifyIconW(uint dwMessage, ref NotifyIconData lpData);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint RegisterWindowMessageW(string lpString);
}
