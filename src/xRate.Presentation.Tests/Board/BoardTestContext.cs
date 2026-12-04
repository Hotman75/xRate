using System.Globalization;
using xRate.Core.Currencies;
using xRate.Core.Helpers;
using xRate.Core.Settings;
using xRate.Core.Tests.TestUtilities;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Board;
using xRate.Presentation.Preferences;
using xRate.Presentation.Tests.Fakes;

namespace xRate.Presentation.Tests.Board;

/// <summary>
/// Ready-to-use controller: EUR source, favorites USD, GBP, JPY, CHF (CHF without a rate), amount "100",
/// invariant culture, batched save over 1 h (nothing is written without FlushAsync).
/// </summary>
internal sealed class BoardTestContext : IDisposable
{
    public static readonly CurrencyCode Eur = CurrencyCode.Parse("EUR");
    public static readonly CurrencyCode Usd = CurrencyCode.Parse("USD");
    public static readonly CurrencyCode Gbp = CurrencyCode.Parse("GBP");
    public static readonly CurrencyCode Jpy = CurrencyCode.Parse("JPY");
    public static readonly CurrencyCode Chf = CurrencyCode.Parse("CHF");

    /// <summary>Tolerated difference on computed amounts (double / decimal rounding of the evaluator).</summary>
    public const double Tolerance = 1e-9;

    private readonly IDisposable _culture;

    public BoardTestContext(AppPreferences? preferences = null, IUiDispatcher? dispatcher = null)
    {
        // Called synchronously by the test: the culture stays active for the whole test.
        _culture = UserCulture.Override(CultureInfo.InvariantCulture);

        Rates = new FakeRatesService { RatesFromEur = { ["USD"] = 1.1, ["GBP"] = 0.85, ["JPY"] = 160 } };
        Preferences = new FakePreferencesService(preferences ?? DefaultPreferences());
        Clock = new ManualTimeProvider(new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero));
        Updater = new PreferencesUpdater(Preferences, Clock, TimeSpan.FromHours(1));
        History = new FakeHistoryService();
        Catalog = new FakeCurrencyCatalog();
        Dispatcher = dispatcher ?? new ImmediateDispatcher();
    }

    public FakeRatesService Rates { get; }

    public FakePreferencesService Preferences { get; }

    public ManualTimeProvider Clock { get; }

    public PreferencesUpdater Updater { get; }

    public FakeHistoryService History { get; }

    public FakeCurrencyCatalog Catalog { get; }

    public IUiDispatcher Dispatcher { get; }

    public int StateChangedCount { get; private set; }

    public static AppPreferences DefaultPreferences() => new()
    {
        SourceCurrency = "EUR",
        Favorites = ["USD", "GBP", "JPY", "CHF"],
        SelectedFavorite = "USD",
        LastAmountText = "100",
    };

    /// <summary>Creates the controller and counts its StateChanged from then on.</summary>
    public BoardController Create(BoardControllerOptions? options = null)
    {
        var controller = new BoardController(Rates, Preferences, Updater, History, Catalog, Dispatcher, options);
        controller.StateChanged += (_, _) => StateChangedCount++;
        return controller;
    }

    /// <summary>Dated rates of <see cref="CreateDated"/>.</summary>
    public FakeHistoricalRates Historical { get; } = new();

    /// <summary>Controller with <see cref="Historical"/>; clock = <see cref="Clock"/> (today 2026-11-30).</summary>
    public BoardController CreateDated(BoardControllerOptions? options = null)
    {
        var controller = new BoardController(Rates, Preferences, Updater, History, Catalog, Dispatcher, Historical, options ?? new BoardControllerOptions { TimeProvider = Clock });
        controller.StateChanged += (_, _) => StateChangedCount++;
        return controller;
    }

    /// <summary>Resets the counter and returns its previous value.</summary>
    public int TakeCount()
    {
        int count = StateChangedCount;
        StateChangedCount = 0;
        return count;
    }

    public void Dispose() => _culture.Dispose();
}
