namespace xRate.Presentation.Localization;

/// <summary>A choice of the language setting.</summary>
/// <param name="Tag"><c>LanguageOverride</c> written when chosen ("fr-FR"); null for "System default".</param>
/// <param name="DisplayName">Shown in the list: native name of the language, or the localized "System default".</param>
public sealed record LanguageOption(string? Tag, string DisplayName)
{
    /// <summary>True for "System default" (follow the Windows display language).</summary>
    public bool IsSystemDefault => Tag is null;
}
