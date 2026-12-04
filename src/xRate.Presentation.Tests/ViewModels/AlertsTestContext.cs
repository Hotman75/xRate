using System.Globalization;
using xRate.Core.Helpers;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Alerts;
using xRate.Presentation.Board;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;
using xRate.Presentation.ViewModels;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>
/// AlertsViewModel ready to use: board EUR → USD (1.1, selected), GBP (0.85), JPY (no rate); alerts in memory;
/// invariant culture.
/// </summary>
internal sealed class AlertsTestContext : IDisposable
{
    private readonly IDisposable _culture;

    public AlertsTestContext(BoardState? board = null, IUiDispatcher? dispatcher = null, Func<string, string, double?>? rateLookup = null)
    {
        _culture = UserCulture.Override(CultureInfo.InvariantCulture);
        Board = new FakeBoardController(board ?? BoardStates.Default(selected: "USD"));
        Manager = new FakeAlertManager(Store);
        Schedule = new AlertScheduleSynchronizer(Store, Task);
        Vm = new AlertsViewModel(
            Manager, Board, Schedule, Notifier, Announcer, dispatcher ?? new ImmediateDispatcher(), EnglishAppTexts.Instance, rateLookup);
    }

    public FakeAlertStore Store { get; } = new();

    public FakeAlertManager Manager { get; }

    public FakeBoardController Board { get; }

    public FakeBackgroundAlertTask Task { get; } = new();

    public AlertScheduleSynchronizer Schedule { get; }

    public FakeAlertNotifier Notifier { get; } = new();

    public FakeAnnouncer Announcer { get; } = new();

    public AlertsViewModel Vm { get; }

    public void Dispose()
    {
        Vm.Dispose();
        _culture.Dispose();
    }
}
