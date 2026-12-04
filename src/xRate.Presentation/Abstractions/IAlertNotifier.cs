namespace xRate.Presentation.Abstractions;

/// <summary>Shows rate alert notifications, implemented by the app (Windows App SDK notifications).</summary>
public interface IAlertNotifier
{
    /// <summary>False when notifications are turned off for xRate (or unsupported): nothing will be shown.</summary>
    bool IsAvailable { get; }

    /// <summary>Shows <paramref name="n"/>; never throws (a failure is swallowed).</summary>
    void Show(AlertNotification n);
}
