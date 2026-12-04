using xRate.Presentation.Abstractions;
using xRate.Presentation.Launch;

namespace xRate.Presentation.Tests.Abstractions;

/// <summary>Null implementations of the phase 6 app services (demo, tests, unsupported system).</summary>
public class NullImplementationsTests
{
    [Fact]
    public void NullAlertNotifier_IsUnavailable_AndShowDoesNothing()
    {
        var notifier = NullAlertNotifier.Instance;

        Assert.False(notifier.IsAvailable);
        notifier.Show(new AlertNotification("EUR/USD is above 1.1000", "1 EUR = 1.1012 USD", "tag", ActivationRequest.None));
    }

    [Fact]
    public async Task NullBackgroundAlertTask_NeverRegisters()
    {
        var task = NullBackgroundAlertTask.Instance;

        Assert.Equal(BackgroundAccess.Unavailable, await task.RegisterAsync(TestContext.Current.CancellationToken));
        Assert.False(task.IsRegistered);
        task.Unregister();
        Assert.False(task.IsRegistered);
    }

    [Fact]
    public async Task NullWidgetRefresher_CompletesImmediately()
    {
        var refresh = NullWidgetRefresher.Instance.RefreshAllAsync(TestContext.Current.CancellationToken);

        Assert.True(refresh.IsCompletedSuccessfully);
        await refresh;
    }

    [Fact]
    public void Instances_AreSingletons()
    {
        Assert.Same(NullAlertNotifier.Instance, NullAlertNotifier.Instance);
        Assert.Same(NullBackgroundAlertTask.Instance, NullBackgroundAlertTask.Instance);
        Assert.Same(NullWidgetRefresher.Instance, NullWidgetRefresher.Instance);
    }
}
