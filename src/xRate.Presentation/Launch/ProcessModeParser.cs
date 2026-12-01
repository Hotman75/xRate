namespace xRate.Presentation.Launch;

/// <summary>
/// Chooses the <see cref="ProcessMode"/> of xRate.App.exe from its command line (Program.Main, before anything else).
/// <list type="bullet">
/// <item><c>-RegisterProcessAsComServer</c> (widget provider COM server) → <see cref="ProcessMode.WidgetProvider"/>;</item>
/// <item><c>-RegisterBackgroundTaskServer</c> (background task COM server) → <see cref="ProcessMode.BackgroundTask"/>;</item>
/// <item>anything else (including <c>----AppNotificationActivated:</c>, <c>-Embedding</c>, protocol, demo) → <see cref="ProcessMode.Gui"/>.</item>
/// </list>
/// Case-insensitive, surrounding spaces ignored; the first COM argument found wins.
/// </summary>
public static class ProcessModeParser
{
    /// <summary>Argument passed by Windows to start the widget provider COM server.</summary>
    public const string WidgetProviderArgument = "-RegisterProcessAsComServer";

    /// <summary>Argument passed by Windows to start the background task COM server.</summary>
    public const string BackgroundTaskArgument = "-RegisterBackgroundTaskServer";

    /// <summary>Mode for <paramref name="args"/> (command line without the executable); <see cref="ProcessMode.Gui"/> when null.</summary>
    public static ProcessMode Parse(IReadOnlyList<string>? args)
    {
        if (args is null) return ProcessMode.Gui;

        foreach (var raw in args)
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            string arg = raw.Trim();
            if (string.Equals(arg, WidgetProviderArgument, StringComparison.OrdinalIgnoreCase)) return ProcessMode.WidgetProvider;
            if (string.Equals(arg, BackgroundTaskArgument, StringComparison.OrdinalIgnoreCase)) return ProcessMode.BackgroundTask;
        }
        return ProcessMode.Gui;
    }
}
