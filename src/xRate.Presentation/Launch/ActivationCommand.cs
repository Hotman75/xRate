namespace xRate.Presentation.Launch;

/// <summary>
/// Command carried by an activation (Jump List task, <c>xrate://compact</c>, <c>xrate://quick</c>,
/// <c>xrate://clipboard</c>) instead of a pair. See <see cref="ActivationParser"/>.
/// </summary>
public enum ActivationCommand
{
    /// <summary>No command: pair or main window only.</summary>
    None,

    /// <summary>Compact window (<c>xrate://compact</c>).</summary>
    CompactWindow,

    /// <summary>"Quick convert" popup (<c>xrate://quick</c>).</summary>
    QuickConvert,

    /// <summary>Clipboard text converted, result in a notification (<c>xrate://clipboard</c>; never the selection).</summary>
    ConvertClipboard
}
