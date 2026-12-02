namespace xRate.Presentation.Abstractions;

/// <summary>Quick convert window of the tray icon (phase 7b §2.4), implemented by the app.</summary>
public interface ITrayPopup
{
    /// <summary>Shows the window anchored to <paramref name="anchor"/> (tray icon position) and gives it the focus.</summary>
    void Show(ScreenPoint anchor);

    /// <summary>Hides the window (no-op when hidden).</summary>
    void Hide();
}
