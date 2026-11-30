using System.Globalization;
using xRate.Core.Helpers;
using xRate.Presentation.Board;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;
using xRate.Presentation.ViewModels;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>
/// MainViewModel sur doublures (contrôleur, presse-papiers, annonces, horloge à minuteries), culture imposée.
/// À créer dans la méthode de test (la culture surchargée suit le flux appelant).
/// </summary>
internal sealed class MainViewModelFixture : IDisposable
{
    private readonly IDisposable _culture;

    public MainViewModelFixture(BoardState? initial = null, string culture = "en-US")
    {
        _culture = UserCulture.Override(CultureInfo.GetCultureInfo(culture));
        Board = new FakeBoardController(initial ?? BoardStates.Default());
        Vm = new MainViewModel(Board, Rates, Clipboard, Announcer, new ImmediateDispatcher(), EnglishAppTexts.Instance, Clock);
        Announcer.Messages.Clear();
    }

    public FakeBoardController Board { get; }

    public FakeRatesService Rates { get; } = new();

    public FakeClipboard Clipboard { get; } = new();

    public FakeAnnouncer Announcer { get; } = new();

    public TimerTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero));

    public MainViewModel Vm { get; }

    public FavoritesViewModel Favorites => Vm.Favorites;

    public FavoriteRowViewModel Row(string code) => Favorites.Rows.Single(r => r.Code.Value == code);

    public void Dispose()
    {
        Vm.Dispose();
        _culture.Dispose();
    }
}
