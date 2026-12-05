namespace xRate.Core.Settings;

/// <summary>
/// Tolerant reading of <see cref="AppPreferences.CopyDecimalSeparator"/>: an unknown name (later version, hand edit)
/// reads as <see cref="CopyDecimalSeparator.Automatic"/> instead of failing the whole preferences.json. Written by name.
/// </summary>
public sealed class CopyDecimalSeparatorJsonConverter() : TolerantEnumJsonConverter<CopyDecimalSeparator>(CopyDecimalSeparator.Automatic);
