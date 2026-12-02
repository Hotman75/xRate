namespace xRate.Presentation.Abstractions;

/// <summary><see cref="ITrayPopup"/> that shows nothing (demo mode, tests, before the app implementation).</summary>
public sealed class NullTrayPopup : ITrayPopup
{
    public static NullTrayPopup Instance { get; } = new();

    public void Show(ScreenPoint anchor)
    {
    }

    public void Hide()
    {
    }
}
