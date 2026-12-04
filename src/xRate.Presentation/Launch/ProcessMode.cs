namespace xRate.Presentation.Launch;

/// <summary>What the xRate.App.exe process was started for (chosen in Program.Main from the command line).</summary>
public enum ProcessMode
{
    /// <summary>Normal app with windows (also a click on a notification or a protocol activation).</summary>
    Gui,

    /// <summary>COM server of the Windows widget provider (<c>-RegisterProcessAsComServer</c>), no UI.</summary>
    WidgetProvider,

    /// <summary>COM server of the background alert check (<c>-RegisterBackgroundTaskServer</c>), no UI.</summary>
    BackgroundTask
}
