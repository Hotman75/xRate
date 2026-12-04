using System.Globalization;
using xRate.Core.Currencies;
using xRate.Core.Services;

namespace xRate.Core.Settings;

/// <summary>
/// Default pair of the Command Palette extension, so that it matches the desktop app. Pure, no I/O. Order:
/// <list type="number">
/// <item>preferences.json (when it exists and is valid): <c>SourceCurrency</c> → first favorite that is not the source;
/// without such a favorite, the source is kept and the target comes from the next layers;</item>
/// <item>settings.json v1 (when it exists and is readable): <c>DefaultFrom</c> → <c>DefaultTo</c>; same code twice keeps
/// <c>DefaultFrom</c> as the source and takes the target from the region;</item>
/// <item>the Windows region (<see cref="RegionDefaults"/>): regional source → first suggestion (France and the euro
/// area: EUR → USD);</item>
/// <item>EUR → USD.</item>
/// </list>
/// </summary>
public static class DefaultPairResolver
{
    private static readonly CurrencyCode Euro = CurrencyCode.Parse("EUR");
    private static readonly CurrencyCode UsDollar = CurrencyCode.Parse("USD");

    /// <summary>Resolves the pair with the suggestion of <paramref name="region"/>.</summary>
    public static ResolvedDefaultPair Resolve(AppPreferences? stored, UserSettings? legacy, RegionInfo region)
    {
        ArgumentNullException.ThrowIfNull(region);
        return Resolve(stored, legacy, RegionDefaults.For(region));
    }

    /// <summary>
    /// Resolves the pair. <paramref name="stored"/>: preferences read from a valid preferences.json, null when the file
    /// is missing or invalid (never the in-memory initial preferences). <paramref name="legacy"/>: settings.json as
    /// read from the file, null when missing or unreadable (never the EUR / USD defaults of <see cref="SettingsService"/>).
    /// </summary>
    public static ResolvedDefaultPair Resolve(AppPreferences? stored, UserSettings? legacy, RegionSuggestion region)
    {
        ArgumentNullException.ThrowIfNull(region);

        if (stored is not null && CurrencyCode.TryParse(stored.SourceCurrency, out var source))
        {
            CurrencyCode target = FirstOther(source, stored.Favorites) ?? FallbackTarget(source, legacy, region);
            return new ResolvedDefaultPair(source, target, DefaultPairOrigin.Preferences);
        }

        if (legacy is not null && CurrencyCode.TryParse(legacy.DefaultFrom, out var from))
        {
            // Same code twice (accepted by the v1 form): the source is kept, the target comes from the region.
            CurrencyCode target = CurrencyCode.TryParse(legacy.DefaultTo, out var to) && to != from
                ? to
                : FallbackTarget(from, legacy: null, region);
            return new ResolvedDefaultPair(from, target, DefaultPairOrigin.LegacySettings);
        }

        if (CurrencyCode.TryParse(region.SourceCurrency, out var regionSource)
            && FirstOther(regionSource, region.Favorites) is { } regionTarget)
        {
            return new ResolvedDefaultPair(regionSource, regionTarget, DefaultPairOrigin.Region);
        }

        return new ResolvedDefaultPair(Euro, UsDollar, DefaultPairOrigin.BuiltIn);
    }

    /// <summary>Suggestion of the current Windows region (United States when Windows reports none).</summary>
    public static RegionSuggestion CurrentRegionSuggestion()
    {
        try
        {
            return RegionDefaults.For(RegionInfo.CurrentRegion);
        }
        catch (ArgumentException)
        {
            return RegionDefaults.For("US", "USD");
        }
    }

    /// <summary>Target when the preferences have no favorite other than the source: settings.json, region, USD, EUR.</summary>
    private static CurrencyCode FallbackTarget(CurrencyCode source, UserSettings? legacy, RegionSuggestion region)
    {
        if (legacy is not null && CurrencyCode.TryParse(legacy.DefaultTo, out var to) && to != source) return to;
        if (FirstOther(source, region.Favorites) is { } suggested) return suggested;
        return source == UsDollar ? Euro : UsDollar;
    }

    /// <summary>First code of <paramref name="codes"/> that parses and differs from <paramref name="source"/>.</summary>
    private static CurrencyCode? FirstOther(CurrencyCode source, IEnumerable<string>? codes)
    {
        if (codes is null) return null;
        foreach (string code in codes)
        {
            if (CurrencyCode.TryParse(code, out var parsed) && parsed != source) return parsed;
        }
        return null;
    }
}
