namespace xRate.Core.Conversions;

/// <summary>Where a <see cref="ConversionRecord"/> comes from.</summary>
public enum ConversionOrigin
{
    /// <summary>Main window or compact mode (amount stable for 2 s).</summary>
    Board,

    /// <summary>"Convert clipboard" shortcut.</summary>
    Clipboard,

    /// <summary>Quick convert window of the tray icon.</summary>
    QuickConvert,
}
