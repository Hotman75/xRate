namespace xRate.Presentation.Abstractions;

/// <summary>Application windows (main and compact), driven by the shell coordinator.</summary>
public interface IShellWindows
{
    bool IsMainVisible { get; }

    bool IsCompactVisible { get; }

    void ShowMain();

    void HideMain();

    void ShowCompact();

    void HideCompact();

    /// <summary>Exits the application (removes the icon and hotkey, flushes preferences).</summary>
    void Exit();
}
