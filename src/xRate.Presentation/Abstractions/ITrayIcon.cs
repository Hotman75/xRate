namespace xRate.Presentation.Abstractions;

/// <summary>Notification area icon.</summary>
public interface ITrayIcon
{
    /// <summary>Shows or removes the icon.</summary>
    bool IsVisible { get; set; }

    /// <summary>Tooltip text.</summary>
    void SetToolTip(string text);

    /// <summary>(Left) click or keyboard activation on the icon.</summary>
    event EventHandler? Activated;

    /// <summary>Context menu requested (right click, Shift+F10, Menu key); argument: anchor position.</summary>
    event EventHandler<ScreenPoint>? MenuRequested;
}
