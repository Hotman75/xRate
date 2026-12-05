namespace xRate.Presentation.Launch;

/// <summary>What the app does with an activation (<see cref="ActivationRouter.Route"/>).</summary>
public enum ActivationRoute
{
    /// <summary>Nothing more (the start window shown by the launch is enough).</summary>
    None,

    /// <summary>Main window shown and activated, then the pair opened when there is one.</summary>
    OpenPair,

    /// <summary>Compact window shown (main window hidden).</summary>
    CompactWindow,

    /// <summary>"Quick convert" popup shown.</summary>
    QuickConvert,

    /// <summary>Clipboard text converted, result in a notification (never the selection).</summary>
    ConvertClipboard
}
