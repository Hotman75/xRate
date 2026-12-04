using System;
using System.Collections.Generic;
using Microsoft.Windows.AppNotifications;
using xRate.Presentation.Launch;

namespace xRate.App.Notifications;

/// <summary>
/// Converts the arguments of a clicked rate alert notification (<c>action=openPair;base=…;quote=…</c>) to the
/// <see cref="ActivationRequest"/> to open, and back (<see cref="ActivationParser"/> holds the format).
/// Used at cold start (<c>ExtendedActivationKind.AppNotification</c>) and by <c>NotificationInvoked</c> (app open).
/// </summary>
public static class NotificationActivation
{
    /// <summary>Pair of the clicked notification; <see cref="ActivationRequest.None"/> when absent or unreadable.</summary>
    public static ActivationRequest FromEventArgs(AppNotificationActivatedEventArgs? args)
    {
        if (args is null) return ActivationRequest.None;
        try
        {
            return FromArguments(args.Arguments);
        }
        catch
        {
            return ActivationRequest.None;
        }
    }

    /// <summary>Pair of the notification arguments; <see cref="ActivationRequest.None"/> when absent or unreadable.</summary>
    public static ActivationRequest FromArguments(IDictionary<string, string>? arguments)
    {
        if (arguments is null || arguments.Count == 0) return ActivationRequest.None;

        // The WinRT projection (IMap) is not an IReadOnlyDictionary: copy it.
        var copy = new Dictionary<string, string>(arguments.Count, StringComparer.Ordinal);
        foreach (var (key, value) in arguments)
        {
            if (key is not null) copy[key] = value ?? string.Empty;
        }
        return ActivationParser.FromNotification(copy);
    }

    /// <summary>Arguments to put in a notification so that its click opens <paramref name="target"/>.</summary>
    public static IReadOnlyDictionary<string, string> ToArguments(ActivationRequest target) =>
        ActivationParser.ToNotificationArguments(target ?? ActivationRequest.None);
}
