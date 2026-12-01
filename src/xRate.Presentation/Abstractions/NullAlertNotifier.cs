namespace xRate.Presentation.Abstractions;

/// <summary><see cref="IAlertNotifier"/> that shows nothing (demo mode, tests, notifications unsupported).</summary>
public sealed class NullAlertNotifier : IAlertNotifier
{
    public static NullAlertNotifier Instance { get; } = new();

    public bool IsAvailable => false;

    public void Show(AlertNotification n)
    {
    }
}
