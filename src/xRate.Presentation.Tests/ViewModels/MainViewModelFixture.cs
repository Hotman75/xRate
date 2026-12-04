using System.Globalization;
using xRate.Core.Helpers;
using xRate.Presentation.Board;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;
using xRate.Presentation.ViewModels;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>
/// MainViewModel on test doubles (controller, clipboard, announcements, clock with timers), culture enforced.
/// With <c>composed: true</c>, full screen (chart, picker, settings, default pair) on simulated preferences,
/// history, catalog and settings.json; otherwise base screen (historical constructor).
/// Create it in the test method (the overridden culture follows the calling flow).
/// </summary>
internal sealed class MainViewModelFixture : IDisposable
{
    private readonly IDisposable _culture;

    public MainViewModelFixture(BoardState? initial = null, string culture = "en-US", bool composed = false)
    {
        _culture = UserCulture.Override(CultureInfo.GetCultureInfo(culture));
        Board = new FakeBoardController(initial ?? BoardStates.Default());
        Services = new MainViewModelServices(History, Preferences, Preferences.UpdateAsync, Catalog, DefaultPairs);
        Vm = new MainViewModel(
            Board, Rates, Clipboard, Announcer, Dispatcher, EnglishAppTexts.Instance, Clock, composed ? Services : null);
        Announcer.Messages.Clear();
    }

    public FakeBoardController Board { get; }

    public FakeRatesService Rates { get; } = new();

    public FakeClipboard Clipboard { get; } = new();

    public FakeAnnouncer Announcer { get; } = new();

    public ImmediateDispatcher Dispatcher { get; } = new();

    public TimerTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero));

    public StubPreferences Preferences { get; } = new();

    public StubHistoryService History { get; } = new();

    public FakeCurrencyCatalog Catalog { get; } = new();

    public FakeDefaultPairStore DefaultPairs { get; } = new();

    public MainViewModelServices Services { get; }

    public MainViewModel Vm { get; }

    public FavoritesViewModel Favorites => Vm.Favorites;

    public FavoriteRowViewModel Row(string code) => Favorites.Rows.Single(r => r.Code.Value == code);

    public void Dispose()
    {
        Vm.Dispose();
        _culture.Dispose();
    }
}
