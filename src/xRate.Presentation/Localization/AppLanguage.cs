namespace xRate.Presentation.Localization;

/// <summary>Interface language offered by xRate (phase 8).</summary>
/// <param name="Tag">BCP-47 tag, same as the resw folder (<c>Strings/fr-FR</c>) and the <c>LanguageOverride</c> value.</param>
/// <param name="NativeName">Name of the language in itself ("Français"), shown in the language setting.</param>
/// <param name="FormatCulture">Specific culture used for numbers and dates when the language is forced and differs
/// from the Windows regional format (<see cref="FormatCulturePolicy"/>).</param>
public sealed record AppLanguage(string Tag, string NativeName, string FormatCulture);
