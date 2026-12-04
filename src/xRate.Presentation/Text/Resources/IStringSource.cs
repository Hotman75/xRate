namespace xRate.Presentation.Text.Resources;

/// <summary>
/// Localized strings by key (resw entries). The app wraps MRT Core (<c>Localization/MrtStringSource</c>), the tests
/// read the resw files directly.
/// </summary>
public interface IStringSource
{
    /// <summary>Value of <paramref name="key"/>; null (or empty) when the key is missing. Never throws.</summary>
    string? Find(string key);

    /// <summary>BCP-47 tag of the strings ("fr-FR"), used for the plural rule.</summary>
    string LanguageTag { get; }
}
