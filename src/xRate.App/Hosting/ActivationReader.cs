using System;
using Microsoft.Windows.AppLifecycle;
using Microsoft.Windows.AppNotifications;
using Windows.ApplicationModel.Activation;
using xRate.App.Notifications;
using xRate.Presentation.Launch;

namespace xRate.App.Hosting;

/// <summary>
/// Pair requested by an activation of the GUI process: <c>xrate://pair?base=…&amp;quote=…</c> (protocol, widget),
/// <c>xrate://alert?from=…&amp;to=…&amp;rate=…</c> (alert editor) or
/// a rate alert notification click (<see cref="ExtendedActivationKind.AppNotification"/>); command of a Jump List task
/// (<c>xrate://compact|quick|clipboard</c>, as launch arguments only: never read from a protocol activation).
/// Anything else (plain launch, <c>xrate://open</c>, unreadable data) gives <see cref="ActivationRequest.None"/>: main
/// window only. Read on the thread that receives the activation, before going to the UI thread.
/// </summary>
internal static class ActivationReader
{
    public static ActivationRequest Read(AppActivationArguments? args)
    {
        if (args is null) return ActivationRequest.None;
        try
        {
            return args.Kind switch
            {
                ExtendedActivationKind.Protocol when args.Data is IProtocolActivatedEventArgs protocol
                    => ActivationParser.FromProtocol(protocol.Uri),
                ExtendedActivationKind.AppNotification when args.Data is AppNotificationActivatedEventArgs notification
                    => NotificationActivation.FromEventArgs(notification),
                // Jump List task: launch whose arguments are the command URI (xrate://quick…); commands only.
                ExtendedActivationKind.Launch when args.Data is ILaunchActivatedEventArgs launch
                    => ActivationParser.FromLaunchArguments(launch.Arguments),
                _ => ActivationRequest.None,
            };
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"ActivationReader: activation data unreadable: {ex.Message}");
            return ActivationRequest.None;
        }
    }
}
