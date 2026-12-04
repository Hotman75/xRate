using System;
using System.Runtime.InteropServices;
using Microsoft.Windows.AppNotifications;
using Microsoft.Windows.AppNotifications.Builder;
using Windows.UI.Notifications;
using xRate.Presentation.Abstractions;

namespace xRate.App.Notifications;

/// <summary>
/// Rate alert notifications through the Windows App SDK (<see cref="AppNotificationManager"/>), shown on an STA
/// thread (<see cref="StaThreadRunner"/>), with a <see cref="ToastNotifier"/> fallback when the process is a COM
/// server where <c>AppNotificationManager.Show()</c> refuses (0x80070032). A click activates xRate with the
/// arguments <c>action=openPair;base=…;quote=…</c> (read back by <see cref="NotificationActivation"/>).
/// </summary>
public sealed class AlertNotifier : IAlertNotifier
{
    private const int ErrorNotSupported = unchecked((int)0x80070032);

    /// <summary>Group of every rate alert notification (with the Tag, identifies a notification to replace).</summary>
    public const string Group = "rateAlerts";

    public bool IsAvailable
    {
        get
        {
            try
            {
                return AppNotificationManager.IsSupported()
                    && AppNotificationManager.Default.Setting == AppNotificationSetting.Enabled;
            }
            catch
            {
                return false;
            }
        }
    }

    public void Show(AlertNotification n)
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

    private static void ShowOnSta(AlertNotification n)
    {
        var notification = Build(n);
        try
        {
            AppNotificationManager.Default.Show(notification);
        }
        catch (COMException ex) when (ex.HResult == ErrorNotSupported)
        {
            ShowWithToastNotifier(notification.Payload, n.Tag);
        }
    }

    private static AppNotification Build(AlertNotification n)
    {
        var builder = new AppNotificationBuilder();
        foreach (var (key, value) in NotificationActivation.ToArguments(n.Target))
        {
            builder.AddArgument(key, value);
        }

        var notification = builder
            .AddText(n.Title)
            .AddText(n.Body)
            .BuildNotification();
        notification.Tag = n.Tag;
        notification.Group = Group;
        return notification;
    }

    /// <summary>
    /// Fallback: Windows toast API with the explicit AUMID of the packaged app ("&lt;PFN&gt;!App", Application Id of
    /// Package.appxmanifest). The click still goes through the <c>ToastActivatorCLSID</c> (AppNotification activation).
    /// </summary>
    private static void ShowWithToastNotifier(string payload, string tag)
    {
        string aumid = $"{Windows.ApplicationModel.Package.Current.Id.FamilyName}!App";
        var xml = new Windows.Data.Xml.Dom.XmlDocument();
        xml.LoadXml(payload);
        var toast = new ToastNotification(xml) { Tag = tag, Group = Group };
        ToastNotificationManager.CreateToastNotifier(aumid).Show(toast);
    }
}
