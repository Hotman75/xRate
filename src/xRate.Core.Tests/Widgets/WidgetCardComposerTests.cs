using System.Globalization;
using System.Text.Json;
using xRate.Core.Currencies;
using xRate.Core.Settings;
using xRate.Core.Tests.TestUtilities;
using xRate.Core.Text;
using xRate.Core.Widgets;

namespace xRate.Core.Tests.Widgets;

public class WidgetCardComposerTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 29, 18, 0, 0, TimeSpan.Zero);

    private static readonly string[] Twelve =
        ["USD", "GBP", "JPY", "CHF", "CAD", "AUD", "CNY", "SEK", "NOK", "DKK", "PLN", "CZK"];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class FixedPreferences(AppPreferences current) : IPreferencesService
    {
        public AppPreferences Current { get; } = current;
        public Task SaveAsync(AppPreferences p, CancellationToken ct = default) => Task.CompletedTask;
        public event EventHandler? Changed { add { } remove { } }
    }

    private sealed class Fixture
    {
        public FakeRatesService Rates { get; } = new()
        {
            LastSyncUtc = Now.UtcDateTime.AddMinutes(-2),
            RatesDate = new DateOnly(2026, 11, 29)
        };

        public FakeHistoryService History { get; } = new();

        public Fixture(int favorites = 3, string source = "EUR")
        {
            Favorites = [.. Twelve.Take(favorites)];
            Source = source;
            for (int i = 0; i < Twelve.Length; i++) Rates.Rates[$"{source}/{Twelve[i]}"] = 1.0969 + i;
        }

        public List<string> Favorites { get; set; }
        public string Source { get; set; }

        public WidgetCardComposer Create() => new(
            new FixedPreferences(new AppPreferences { SourceCurrency = Source, Favorites = Favorites }),
            Rates, History, CurrencyCatalog.CreateFrozen(), new ManualTimeProvider(Now),
            EnglishSyncTexts.Instance, TimeZoneInfo.Utc, () => CultureInfo.GetCultureInfo("en-US"));

        public async Task<JsonElement> ComposeAsync(WidgetSize size, bool refreshIfStale = false)
        {
            string json = await Create().ComposeJsonAsync(size, refreshIfStale, Ct);
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.Clone();
        }
    }

    private static string[] RowCodes(JsonElement card) =>
        [.. card.GetProperty("rows").EnumerateArray().Select(r => r.GetProperty("code").GetString()!)];

    [Theory]
    [InlineData(WidgetSize.Small)]
    [InlineData(WidgetSize.Medium)]
    [InlineData(WidgetSize.Large)]
    public async Task NoFavorite_EmptyCard_NoHistoryCall(WidgetSize size)
    {
        var fixture = new Fixture(favorites: 0);

        var card = await fixture.ComposeAsync(size);

        Assert.False(card.GetProperty("hasRows").GetBoolean());
        Assert.Empty(RowCodes(card));
        Assert.Equal("Add favorites in xRate", card.GetProperty("emptyText").GetString());
        Assert.Equal("1 EUR", card.GetProperty("baseLabel").GetString());
        Assert.Empty(fixture.History.SparklineCalls);
    }

    [Fact]
    public async Task OneFavorite_Small_AmountOneRateAndSparkline()
    {
        var card = await new Fixture(favorites: 1).ComposeAsync(WidgetSize.Small);

        Assert.Equal("small", card.GetProperty("size").GetString());
        Assert.Equal("EUR", card.GetProperty("baseCode").GetString());
        var row = Assert.Single(card.GetProperty("rows").EnumerateArray());
        Assert.Equal("USD", row.GetProperty("code").GetString());
        Assert.Equal("1.0969", row.GetProperty("value").GetString());
        Assert.StartsWith("data:image/svg+xml;base64,", row.GetProperty("spark").GetString());
        Assert.NotEqual(string.Empty, row.GetProperty("changeText").GetString());
    }

    [Theory]
    [InlineData(1, WidgetSize.Medium, 1)]
    [InlineData(3, WidgetSize.Small, 1)]
    [InlineData(3, WidgetSize.Medium, 3)]
    [InlineData(3, WidgetSize.Large, 3)]
    [InlineData(5, WidgetSize.Medium, 3)]
    [InlineData(5, WidgetSize.Large, 5)]
    [InlineData(12, WidgetSize.Small, 1)]
    [InlineData(12, WidgetSize.Medium, 3)]
    [InlineData(12, WidgetSize.Large, 5)]
    public async Task Favorites_FirstRowsFittingTheSize(int favorites, WidgetSize size, int expectedRows)
    {
        var fixture = new Fixture(favorites);

        var card = await fixture.ComposeAsync(size);

        Assert.Equal(Twelve.Take(expectedRows), RowCodes(card));
        Assert.True(card.GetProperty("hasRows").GetBoolean());
        var call = Assert.Single(fixture.History.SparklineCalls);
        Assert.Equal(expectedRows, call.Count);   // history asked only for the rows shown
    }

    [Fact]
    public async Task EmptyCache_UnknownValues_FooterUnknown()
    {
        var fixture = new Fixture(favorites: 3);
        fixture.Rates.Rates.Clear();
        fixture.Rates.LastSyncUtc = null;
        fixture.Rates.RatesDate = null;

        var card = await fixture.ComposeAsync(WidgetSize.Medium);

        Assert.All(card.GetProperty("rows").EnumerateArray(), r => Assert.Equal("—", r.GetProperty("value").GetString()));
        Assert.Contains("Last sync unknown", card.GetProperty("footer").GetString());
        Assert.Equal("Last sync unknown", card.GetProperty("footerShort").GetString());
    }

    [Fact]
    public async Task CachedRatesThrow_CardStillComposed()
    {
        var fixture = new Fixture(favorites: 3);
        fixture.Rates.CachedRatesError = new IOException("locked");

        var card = await fixture.ComposeAsync(WidgetSize.Medium);

        Assert.Equal(3, RowCodes(card).Length);
    }

    [Fact]
    public async Task HistoryFails_RowsWithoutSparkline()
    {
        var fixture = new Fixture(favorites: 3);
        fixture.History.SparklinesError = new HttpRequestException("offline");

        var card = await fixture.ComposeAsync(WidgetSize.Medium);

        Assert.Equal(3, RowCodes(card).Length);
        Assert.All(card.GetProperty("rows").EnumerateArray(), r =>
        {
            Assert.Equal(string.Empty, r.GetProperty("spark").GetString());
            Assert.Equal(string.Empty, r.GetProperty("changeText").GetString());
            Assert.NotEqual("—", r.GetProperty("value").GetString());
        });
    }

    [Fact]
    public async Task HistoryCanceled_Throws()
    {
        var fixture = new Fixture(favorites: 1);
        using var cts = new CancellationTokenSource();
        fixture.History.SparklinesError = new OperationCanceledException(cts.Token);
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => fixture.Create().ComposeJsonAsync(WidgetSize.Small, false, cts.Token));
    }

    [Fact]
    public async Task Footer_SourceDateAndSync_RefreshText()
    {
        var card = await new Fixture().ComposeAsync(WidgetSize.Medium);

        string footer = card.GetProperty("footer").GetString()!;
        Assert.Contains("Frankfurter", footer);
        Assert.Contains("2 min ago", footer);
        Assert.Equal("Refresh", card.GetProperty("refreshText").GetString());
        Assert.Equal("equals", card.GetProperty("equalsText").GetString());
    }

    [Fact]
    public async Task UnknownAndDuplicateFavorites_Skipped()
    {
        var fixture = new Fixture { Favorites = ["ZZZZ", "USD", "usd", "GBP"] };

        var card = await fixture.ComposeAsync(WidgetSize.Large);

        Assert.Equal(["USD", "GBP"], RowCodes(card));
    }

    [Fact]
    public async Task InvalidSource_FallsBackToEur()
    {
        var fixture = new Fixture(favorites: 1) { Source = "??" };
        fixture.Rates.Rates["EUR/USD"] = 1.5;

        var card = await fixture.ComposeAsync(WidgetSize.Small);

        Assert.Equal("EUR", card.GetProperty("baseCode").GetString());
    }

    [Theory]
    [InlineData(120, true, 1)]   // 2 h old, asked: refresh
    [InlineData(30, true, 0)]    // fresh: no refresh
    [InlineData(120, false, 0)]  // not asked
    public async Task RefreshIfStale_RefreshesOnlyWhenOlderThanOneHour(int ageMinutes, bool refreshIfStale, int expected)
    {
        var fixture = new Fixture();
        fixture.Rates.LastSyncUtc = Now.UtcDateTime.AddMinutes(-ageMinutes);

        await fixture.ComposeAsync(WidgetSize.Medium, refreshIfStale);

        Assert.Equal(expected, fixture.Rates.ForceRefreshCount);
    }

    [Fact]
    public async Task RefreshIfStale_NeverSynced_Refreshes_ThenUsesNewRates()
    {
        var fixture = new Fixture(favorites: 1);
        fixture.Rates.Rates.Clear();
        fixture.Rates.LastSyncUtc = null;
        fixture.Rates.OnForceRefresh = () => fixture.Rates.Rates["EUR/USD"] = 1.2345;

        var card = await fixture.ComposeAsync(WidgetSize.Small, refreshIfStale: true);

        Assert.Equal(1, fixture.Rates.ForceRefreshCount);
        Assert.Equal("1.2345", card.GetProperty("rows")[0].GetProperty("value").GetString());
    }

    [Fact]
    public async Task RefreshIfStale_AlreadySyncing_NoSecondRefresh()
    {
        var fixture = new Fixture();
        fixture.Rates.LastSyncUtc = null;
        fixture.Rates.IsSyncing = true;

        await fixture.ComposeAsync(WidgetSize.Medium, refreshIfStale: true);

        Assert.Equal(0, fixture.Rates.ForceRefreshCount);
    }

    [Fact]
    public async Task RefreshThrows_CardComposedFromOldCache()
    {
        var fixture = new Fixture(favorites: 1);
        fixture.Rates.LastSyncUtc = null;
        fixture.Rates.OnForceRefresh = () => throw new HttpRequestException("offline");

        var card = await fixture.ComposeAsync(WidgetSize.Small, refreshIfStale: true);

        Assert.Equal("1.0969", card.GetProperty("rows")[0].GetProperty("value").GetString());
    }

    [Fact]
    public async Task UnknownSize_Throws()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => new Fixture().Create().ComposeJsonAsync((WidgetSize)42, false, Ct));
    }

    // ---------- Per-widget state (Swap / Next of the small card) ----------

    private static async Task<JsonElement> ComposeAsync(Fixture fixture, WidgetSize size, WidgetViewState state)
    {
        string json = await fixture.Create().ComposeJsonAsync(size, state, false, Ct);
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }

    [Fact]
    public async Task State_Default_SameCardAsWithoutState()
    {
        var fixture = new Fixture(favorites: 3);

        string withoutState = await fixture.Create().ComposeJsonAsync(WidgetSize.Small, false, Ct);
        string withDefault = await fixture.Create().ComposeJsonAsync(WidgetSize.Small, WidgetViewState.Default, false, Ct);

        Assert.Equal(withoutState, withDefault);
    }

    [Theory]
    [InlineData(1, "GBP", "pair=2;inverted=0")]
    [InlineData(2, "JPY", "pair=0;inverted=0")]
    [InlineData(4, "GBP", "pair=2;inverted=0")]   // wrapped: 4 % 3 = 1
    public async Task State_Small_ShowsTheIndexedFavorite(int index, string code, string nextState)
    {
        var card = await ComposeAsync(new Fixture(favorites: 3), WidgetSize.Small, new WidgetViewState(index, false));

        Assert.Equal([code], RowCodes(card));
        Assert.True(card.GetProperty("hasNext").GetBoolean());
        Assert.Equal(nextState, card.GetProperty("nextState").GetString());
    }

    [Fact]
    public async Task State_Small_Inverted_OneOverRate()
    {
        var card = await ComposeAsync(new Fixture(favorites: 1), WidgetSize.Small, new WidgetViewState(0, true));

        Assert.Equal((1 / 1.0969).ToString("0.####", CultureInfo.InvariantCulture),
            card.GetProperty("rows")[0].GetProperty("value").GetString());
        Assert.Equal("1 USD → EUR", card.GetProperty("pairLabel").GetString());
        Assert.False(card.GetProperty("hasNext").GetBoolean());
        Assert.True(card.GetProperty("canSwap").GetBoolean());
    }

    [Theory]
    [InlineData(WidgetSize.Medium)]
    [InlineData(WidgetSize.Large)]
    public async Task State_MediumAndLarge_Ignored(WidgetSize size)
    {
        var fixture = new Fixture(favorites: 5);

        string withoutState = await fixture.Create().ComposeJsonAsync(size, false, Ct);
        string withState = await fixture.Create().ComposeJsonAsync(size, new WidgetViewState(3, true), false, Ct);

        Assert.Equal(withoutState, withState);
    }
}
