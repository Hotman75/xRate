using System;
using System.Diagnostics;
using Microsoft.Windows.AppNotifications;
using xRate.Presentation.Launch;

namespace xRate.App.Notifications;

/// <summary>
/// Registration of the process with <see cref="AppNotificationManager"/> (GUI mode, never in demo) and relay of
/// <see cref="AppNotificationManager.NotificationInvoked"/> (click on a notification while xRate runs).
/// <list type="bullet">
/// <item><see cref="TryRegister"/> is called by Program.Main before any <c>GetActivatedEventArgs()</c> (required for
/// a cold start by a click to be reported as <c>ExtendedActivationKind.AppNotification</c>).</item>
/// <item>The App installs the handler once its windows exist (<see cref="SetHandler"/>); a click received before is
/// kept and delivered then. The handler is called on a background thread.</item>
/// </list>
/// </summary>
internal static class AppNotificationRegistration
{
    private static readonly object Gate = new();
    private static Action<ActivationRequest>? _handler;
    private static ActivationRequest? _pending;

    /// <summary>True once <see cref="AppNotificationManager.Register()"/> succeeded.</summary>
    public static bool IsRegistered { get; private set; }

    /// <summary>
    /// Subscribes to the clicks then registers the process. Never throws: a failure (unpackaged run, system
    /// error) leaves the notifications without click routing but must not prevent the start.
    /// </summary>
    public static bool TryRegister()
    {
        if (IsRegistered) return true;

        var manager = AppNotificationManager.Default;
        try
        {
            manager.NotificationInvoked += OnNotificationInvoked;
            manager.Register();
            IsRegistered = true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"AppNotificationRegistration: Register failed: {ex.Message}");
            try
            {
                manager.NotificationInvoked -= OnNotificationInvoked;
            }
            catch
            {
                // Nothing more to undo.
            }
        }
        return IsRegistered;
    }

    /// <summary>
    /// Withdraws THIS process (short-lived second instance that redirected its activation): <c>Unregister()</c>
    /// only revokes the registration of the calling process (<c>UnregisterAll()</c> would remove the app's, main
    /// instance included). Never throws.
    /// </summary>
    public static void TryUnregister()
    {
        if (!IsRegistered) return;
        var manager = AppNotificationManager.Default;
        try
        {
            manager.NotificationInvoked -= OnNotificationInvoked;
            manager.Unregister();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"AppNotificationRegistration: Unregister failed: {ex.Message}");
        }
        IsRegistered = false;
    }

    /// <summary>Installs (or removes, with null) the receiver of the clicks; delivers a click received before.</summary>
    public static void SetHandler(Action<ActivationRequest>? handler)
    {
        ActivationRequest? pending;
        lock (Gate)
        {
            _handler = handler;
            pending = handler is null ? null : _pending;
            _pending = null;
        }
        if (pending is not null) handler!(pending);
    }

    private static void OnNotificationInvoked(AppNotificationManager sender, AppNotificationActivatedEventArgs args)
    {
        var request = NotificationActivation.FromEventArgs(args);
        Action<ActivationRequest>? handler;
        lock (Gate)
        {
            handler = _handler;
            if (handler is null) _pending = request;
        }

        try
        {
            handler?.Invoke(request);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"AppNotificationRegistration: click not handled: {ex.Message}");
        }
    }
}
