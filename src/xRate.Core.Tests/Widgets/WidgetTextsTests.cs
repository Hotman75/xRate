using System.Globalization;
using System.Text.Json;
using xRate.Core.Currencies;
using xRate.Core.Settings;
using xRate.Core.Tests.TestUtilities;
using xRate.Core.Text;
using xRate.Core.Widgets;

namespace xRate.Core.Tests.Widgets;

public class WidgetTextsTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 29, 18, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class FixedPreferences(AppPreferences current) : IPreferencesService
    {
        public AppPreferences Current { get; } = current;
        public Task SaveAsync(AppPreferences p, CancellationToken ct = default) => Task.CompletedTask;
        public event EventHandler? Changed { add { } remove { } }
    }

    private sealed class FrenchSync : ISyncTexts
    {
        public string JustNow => "à l’instant";
        public string MinutesAgo(int minutes) => $"il y a {minutes} min";
        public string HoursAgo(int hours) => $"il y a {hours} h";
        public string OnDateAt(string dateText, string timeText) => $"le {dateText} à {timeText}";
        public string RatesFrom(string dateText) => $"Taux du {dateText}";
        public string Synced(string relative, bool capitalized) => (capitalized ? "Synchronisé " : "synchronisé ") + relative;
        public string LastSync(string relative, bool capitalized) => (capitalized ? "Dernière synchro " : "dernière synchro ") + relative;
        public string LastSyncUnknown => "Dernière synchro inconnue";
        public string Syncing => "Synchronisation…";
        public string NoRatesOffline => "Aucun taux hors ligne";
        public string Offline => "Hors ligne";
        public string UpdateFailed => "Échec de la mise à jour";
        public string Separator => " · ";
    }

    private static readonly WidgetTexts French =
        new("égale", "Ajoutez des favoris dans xRate", "Actualiser", new FrenchSync());

    private static async Task<JsonElement> ComposeAsync(WidgetCardComposer composer)
    {
        string json = await composer.ComposeJsonAsync(WidgetSize.Medium, false, Ct);
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }

    private static WidgetCardComposer Composer(string[] favorites, WidgetTexts? texts, bool internalCtor)
    {
        var rates = new FakeRatesService { LastSyncUtc = Now.UtcDateTime.AddMinutes(-2), RatesDate = new DateOnly(2026, 11, 29) };
        rates.Rates["EUR/USD"] = 1.0969;
        var prefs = new FixedPreferences(new AppPreferences { SourceCurrency = "EUR", Favorites = [.. favorites] });
        return internalCtor
            ? new WidgetCardComposer(prefs, rates, new FakeHistoryService(), CurrencyCatalog.CreateFrozen(),
                new ManualTimeProvider(Now), texts ?? WidgetTexts.English, TimeZoneInfo.Utc, () => CultureInfo.GetCultureInfo("fr-FR"))
            : new WidgetCardComposer(prefs, rates, new FakeHistoryService(), CurrencyCatalog.CreateFrozen(),
                new ManualTimeProvider(Now), texts);
    }

    [Fact]
    public void English_MatchesWidgetCardInputDefaults()
    {
        var input = new WidgetCardInput(WidgetSize.Small, CurrencyCode.Parse("EUR"), 1, [], null, null, null, Now.UtcDateTime);

        Assert.Equal(input.EqualsText, WidgetTexts.English.EqualsText);
        Assert.Equal(input.EmptyText, WidgetTexts.English.EmptyText);
        Assert.Equal(input.RefreshText, WidgetTexts.English.RefreshText);
        Assert.Same(EnglishSyncTexts.Instance, WidgetTexts.English.Sync);
    }

    [Fact]
    public async Task FrenchTexts_ReachTheCard()
    {
        var card = await ComposeAsync(Composer(["USD"], French, internalCtor: true));

        Assert.Equal("égale", card.GetProperty("equalsText").GetString());
        Assert.Equal("Actualiser", card.GetProperty("refreshText").GetString());
        Assert.Contains("il y a 2 min", card.GetProperty("footer").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task FrenchTexts_EmptyCard()
    {
        var card = await ComposeAsync(Composer([], French, internalCtor: true));

        Assert.Equal("Ajoutez des favoris dans xRate", card.GetProperty("emptyText").GetString());
    }

    [Fact]
    public async Task PublicConstructor_NoTexts_IsEnglish()
    {
        var card = await ComposeAsync(Composer(["USD"], null, internalCtor: false));

        Assert.Equal("equals", card.GetProperty("equalsText").GetString());
        Assert.Equal("Refresh", card.GetProperty("refreshText").GetString());
    }

    [Fact]
    public async Task PublicConstructor_WithTexts_UsesThem()
    {
        var card = await ComposeAsync(Composer(["USD"], French, internalCtor: false));

        Assert.Equal("Actualiser", card.GetProperty("refreshText").GetString());
    }
}
