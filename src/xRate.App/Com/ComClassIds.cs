using System;

namespace xRate.App.Com;

/// <summary>
/// CLSID of the COM classes served by xRate.App.exe (phase 6). Must match Package.appxmanifest
/// (<c>com:ExeServer</c>, <c>ToastActivatorCLSID</c>, <c>CreateInstance ClassId</c>). Never change them once shipped:
/// pinned widgets, registered background tasks and pending notifications refer to them.
/// The string constants are for <c>[Guid(...)]</c> attributes; the <see cref="Guid"/> fields for code.
/// </summary>
public static class ComClassIds
{
    /// <summary>Windows widget provider (<c>-RegisterProcessAsComServer</c>).</summary>
    public const string WidgetProvider = "4B25B0EF-E57B-4824-A48D-75E67BDC608E";

    /// <summary>Background alert check task (<c>-RegisterBackgroundTaskServer</c>), used by <c>SetTaskEntryPointClsid</c>.</summary>
    public const string BackgroundTask = "E6FAA4AE-D5D5-4020-A4C8-E5CC23756A29";

    /// <summary>Notification activator (<c>----AppNotificationActivated:</c>, <c>ToastActivatorCLSID</c>).</summary>
    public const string Toast = "F699F28E-B5EA-4E11-91D2-25C3294752E1";

    /// <summary><see cref="WidgetProvider"/> as a <see cref="Guid"/>.</summary>
    public static readonly Guid WidgetProviderClsid = new(WidgetProvider);

    /// <summary><see cref="BackgroundTask"/> as a <see cref="Guid"/>.</summary>
    public static readonly Guid BackgroundTaskClsid = new(BackgroundTask);

    /// <summary><see cref="Toast"/> as a <see cref="Guid"/>.</summary>
    public static readonly Guid ToastClsid = new(Toast);
}
