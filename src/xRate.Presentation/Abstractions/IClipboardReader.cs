namespace xRate.Presentation.Abstractions;

/// <summary>
/// Reads the clipboard without the focus (phase 7b §2.3, implemented by the app over Win32 <c>CF_UNICODETEXT</c>).
/// The text read is never logged.
/// </summary>
public interface IClipboardReader
{
    /// <summary>Text of the clipboard; null when empty, not text, or busy (opened by another app). Never throws.</summary>
    string? TryGetText();

    /// <summary>
    /// Copies the selection of the foreground app (simulated Ctrl+C) and waits up to <paramref name="timeout"/> for the
    /// clipboard to change. False when nothing was copied in time. Never throws.
    /// </summary>
    bool TryCopySelection(TimeSpan timeout);
}
