namespace xRate.Core.Settings;

/// <summary>Layer that supplied a <see cref="ResolvedDefaultPair"/> (first match wins, in this order).</summary>
public enum DefaultPairOrigin
{
    /// <summary>preferences.json: source currency, then its first favorite.</summary>
    Preferences,

    /// <summary>settings.json v1: <c>DefaultFrom</c> → <c>DefaultTo</c>.</summary>
    LegacySettings,

    /// <summary>Windows region: regional source, then its first suggested favorite (<see cref="RegionDefaults"/>).</summary>
    Region,

    /// <summary>Last resort when no layer gives a usable pair: EUR → USD.</summary>
    BuiltIn,
}
