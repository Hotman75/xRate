using xRate.Presentation.Abstractions;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>Notifier recording the notifications shown.</summary>
internal sealed class FakeAlertNotifier : IAlertNotifier
{
    public bool IsAvailable { get; set; } = true;

    public List<AlertNotification> Shown { get; } = [];

    public void Show(AlertNotification n) => Shown.Add(n);
}
