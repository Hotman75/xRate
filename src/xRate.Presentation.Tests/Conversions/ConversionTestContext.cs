using System.Globalization;
using xRate.Core.Currencies;
using xRate.Core.Models;
using xRate.Presentation.Conversions;
using xRate.Presentation.Palette.Search;
using xRate.Presentation.Tests.Fakes;

namespace xRate.Presentation.Tests.Conversions;

/// <summary>
/// Moteur de conversion prêt à l'emploi : défauts USD → EUR, USD>EUR 0,92 et GBP>EUR 1,16 en cache,
/// culture invariante, aujourd'hui 2026-11-30 (midi UTC).
/// </summary>
internal sealed class ConversionTestContext
{
    public static readonly DateTime Now = new(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);
    public static readonly DateOnly March1 = new(2024, 3, 1);

    public ConversionTestContext()
    {
        Rates.Cache[ScriptedRatesService.Key("USD", "EUR")] = (0.92, Now);
        Rates.Cache[ScriptedRatesService.Key("GBP", "EUR")] = (1.16, Now);
        Rates.RatesDate = new DateOnly(2026, 11, 30);
        Clock = new TimerTimeProvider(new DateTimeOffset(Now));
        Defaults = new ConversionDefaults(CurrencyCode.Parse("USD"), CurrencyCode.Parse("EUR"));
        Engine = new ConversionEngine(
            new PaletteRateAcquirer(Rates, _ => Task.FromResult(SyncStatus.Ok), () => Now, Historical),
            Preferences,
            () => Defaults,
            Clock,
            () => CultureInfo.InvariantCulture);
    }

    public ScriptedRatesService Rates { get; } = new();

    public FakeHistoricalRates Historical { get; } = new();

    public StubPreferences Preferences { get; } = new();

    public TimerTimeProvider Clock { get; }

    public FakeConversionHistory History { get; } = new();

    public ConversionDefaults Defaults { get; set; }

    public ConversionEngine Engine { get; }

    public Task<ConversionOutcome> ConvertAsync(string text) => Engine.ConvertAsync(text, TestContext.Current.CancellationToken);
}
