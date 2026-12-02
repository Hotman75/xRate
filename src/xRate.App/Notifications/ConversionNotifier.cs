using System;
using System.Runtime.InteropServices;
using Microsoft.Windows.AppNotifications;
using Microsoft.Windows.AppNotifications.Builder;
using Windows.UI.Notifications;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Launch;

namespace xRate.App.Notifications;

/// <summary>
/// Notification of a clipboard conversion (phase 7b §2.3), built like <see cref="AlertNotifier"/>: Windows App SDK
/// notification shown on an STA thread (<see cref="StaThreadRunner"/>), <see cref="ToastNotifier"/> fallback when
/// <c>AppNotificationManager.Show()</c> refuses (0x80070032, COM server process). Group <see cref="Group"/> and the
/// fixed tag <see cref="Tag"/>: a new conversion replaces the previous notification.
/// A click opens the pair of <see cref="ConversionNotification.Target"/> through the same arguments as the rate
/// alerts (<c>action=openPair;base=…;quote=…</c>, read back by <see cref="NotificationActivation"/>, equivalent to
/// <c>xrate://pair?base=…&amp;quote=…</c>); without a target the click just opens xRate.
/// </summary>
public sealed class ConversionNotifier : IConversionNotifier
{
    private const int ErrorNotSupported = unchecked((int)0x80070032);

    /// <summary>Group of the conversion notifications.</summary>
    public const string Group = "conversions";

    /// <summary>Fixed tag: only one conversion notification at a time.</summary>
    public const string Tag = "clipboard";

    public void Show(ConversionNotification n)
    {
        if (n is null) return;

        try
        {
            StaThreadRunner.Run(() => ShowOnSta(n));
        }
        catch
        {
            // Never throws (contract): notifications off, unpackaged run, system error...
        }
    }

    private static void ShowOnSta(ConversionNotification n)
    {
        var notification = Build(n);
        try
        {
            AppNotificationManager.Default.Show(notification);
        }
        catch (COMException ex) when (ex.HResult == ErrorNotSupported)
        {
            ShowWithToastNotifier(notification.Payload);
        }
    }

    private static AppNotification Build(ConversionNotification n)
    {
        var builder = new AppNotificationBuilder();
        foreach (var (key, value) in NotificationActivation.ToArguments(n.Target ?? ActivationRequest.None))
        {
            builder.AddArgument(key, value);
        }

        builder.AddText(n.Title ?? string.Empty);
        if (!string.IsNullOrEmpty(n.Body)) builder.AddText(n.Body);

        var notification = builder.BuildNotification();
        notification.Tag = Tag;
        notification.Group = Group;
        return notification;
    }

    /// <summary>Fallback with the explicit AUMID of the packaged app (same as <see cref="AlertNotifier"/>).</summary>
    private static void ShowWithToastNotifier(string payload)
    {
        string aumid = $"{Windows.ApplicationModel.Package.Current.Id.FamilyName}!App";
        var xml = new Windows.Data.Xml.Dom.XmlDocument();
        xml.LoadXml(payload);
        var toast = new ToastNotification(xml) { Tag = Tag, Group = Group };
        ToastNotificationManager.CreateToastNotifier(aumid).Show(toast);
    }
}
