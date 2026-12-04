using System.Collections.Concurrent;
using System.Globalization;

namespace xRate.Core.Currencies;

/// <summary>
/// Currency names from the ICU of Windows (<c>ucurr_getName</c>, long name). Rules:
/// <list type="bullet">
/// <item>English language (or blank / invalid tag): catalog name unchanged, ICU is not called;</item>
/// <item>no ICU name (crypto assets such as BTC, unknown code): catalog name (English);</item>
/// <item>first letter upper-cased in the culture of the language ("dollar des États-Unis" → "Dollar des États-Unis"):
/// names are shown as list labels;</item>
/// <item>icu.dll missing or failing: English names from then on, never an exception.</item>
/// </list>
/// Results are cached by (language, code); thread-safe.
/// </summary>
public sealed class IcuCurrencyNameLocalizer : ICurrencyNameLocalizer
{
    private readonly Func<string, string, string?> _lookup;
    private readonly ConcurrentDictionary<(string Language, string Code), string?> _cache = new();
    private volatile bool _unavailable;

    /// <summary>Process-wide instance (shares the cache between the app's catalogs).</summary>
    public static IcuCurrencyNameLocalizer Shared { get; } = new();

    public IcuCurrencyNameLocalizer() : this(IcuCurrencyNative.GetLongName)
    {
    }

    /// <param name="lookup">(code, ICU locale "fr_FR") → name or null; may throw like the native call (tests).</param>
    internal IcuCurrencyNameLocalizer(Func<string, string, string?> lookup)
    {
        ArgumentNullException.ThrowIfNull(lookup);
        _lookup = lookup;
        _unavailable = !OperatingSystem.IsWindowsVersionAtLeast(10, 0, 18362);
    }

    /// <summary>False once icu.dll turned out to be missing or unusable: every name is then the English one.</summary>
    public bool IsAvailable => !_unavailable;

    /// <inheritdoc />
    public string GetName(CurrencyInfo currency, string? languageTag)
    {
        ArgumentNullException.ThrowIfNull(currency);
        if (_unavailable || currency.Code.IsEmpty) return currency.Name;

        // ucurr_getName reads only the first 3 letters (USDT would come back as "US dollar"), and a 3-letter crypto
        // code may collide with a historical ISO code: only 3-letter non-crypto codes go to ICU.
        if (currency.Code.Value.Length != 3 || currency.Kind == CurrencyKind.Crypto) return currency.Name;

        string? language = NormalizeLanguage(languageTag);
        if (language is null || IsEnglish(language)) return currency.Name;

        string? localized = _cache.GetOrAdd((language, currency.Code.Value), Lookup);
        return localized ?? currency.Name;
    }

    private string? Lookup((string Language, string Code) key)
    {
        if (_unavailable) return null;
        try
        {
            string? name = _lookup(key.Code, key.Language.Replace('-', '_'));
            return name is null ? null : CapitalizeFirst(name, key.Language);
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        {
            _unavailable = true;
            System.Diagnostics.Debug.WriteLine($"IcuCurrencyNameLocalizer: ICU unavailable ({ex.GetType().Name}), English names.");
            return null;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"IcuCurrencyNameLocalizer: no name for {key.Code} in {key.Language}: {ex.Message}");
            return null;
        }
    }

    /// <summary>Trimmed tag with '-' separators, or null when blank.</summary>
    private static string? NormalizeLanguage(string? languageTag)
    {
        if (string.IsNullOrWhiteSpace(languageTag)) return null;
        return languageTag.Trim().Replace('_', '-');
    }

    private static bool IsEnglish(string language) =>
        language.Equals("en", StringComparison.OrdinalIgnoreCase)
        || language.StartsWith("en-", StringComparison.OrdinalIgnoreCase);

    private static string CapitalizeFirst(string name, string language)
    {
        if (name.Length == 0 || !char.IsLower(name[0])) return name;
        TextInfo text;
        try
        {
            text = CultureInfo.GetCultureInfo(language).TextInfo;
        }
        catch (CultureNotFoundException)
        {
            text = CultureInfo.InvariantCulture.TextInfo;
        }
        return text.ToUpper(name[0]) + name[1..];
    }
}
