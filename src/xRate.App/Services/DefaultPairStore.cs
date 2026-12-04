using System.Threading.Tasks;
using xRate.Core.Currencies;
using xRate.Core.Services;
using xRate.Presentation.Abstractions;

namespace xRate.App.Services;

/// <summary>
/// <see cref="IDefaultPairStore"/> over the v1.1 <see cref="SettingsService"/>: settings.json keeps its v1 format
/// (DefaultFrom, DefaultTo) and is written through AtomicFile. Every <see cref="Load"/> re-reads the file,
/// because the v1 extension may have rewritten it while the app was in the background.
/// </summary>
public sealed class DefaultPairStore : IDefaultPairStore
{
    private static readonly CurrencyCode FallbackFrom = CurrencyCode.Parse("EUR");
    private static readonly CurrencyCode FallbackTo = CurrencyCode.Parse("USD");

    private readonly SettingsService _settings;

    public DefaultPairStore() : this(new SettingsService())
    {
    }

    public DefaultPairStore(SettingsService settings)
    {
        _settings = settings;
    }

    public DefaultPair Load()
    {
        // forceReload: same as v1.1 on activation. SettingsService already replaces unknown codes by EUR/USD.
        var settings = _settings.GetSettings(forceReload: true);
        var from = CurrencyCode.TryParse(settings.DefaultFrom, out var parsedFrom) ? parsedFrom : FallbackFrom;
        var to = CurrencyCode.TryParse(settings.DefaultTo, out var parsedTo) ? parsedTo : FallbackTo;
        return new DefaultPair(from, to);
    }

    public Task SaveAsync(DefaultPair pair) =>
        // Same object as v1.1 "Set default": only the two v1 fields, AtomicFile write, errors logged and swallowed.
        _settings.SaveSettingsAsync(new UserSettings
        {
            DefaultFrom = pair.From.Value,
            DefaultTo = pair.To.Value,
        });
}
