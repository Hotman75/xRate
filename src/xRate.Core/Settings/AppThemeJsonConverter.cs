namespace xRate.Core.Settings;

/// <summary>
/// Tolerant reading of <see cref="AppPreferences.Theme"/>: an unknown theme name (later version, hand edit) reads as
/// <see cref="AppTheme.System"/> instead of failing the whole preferences.json. Written by name, as before.
/// </summary>
public sealed class AppThemeJsonConverter() : TolerantEnumJsonConverter<AppTheme>(AppTheme.System);
