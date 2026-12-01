using xRate.Core.Text;

namespace xRate.Presentation.Palette;

/// <summary>
/// Texts of the Command Palette extension. One member per resw key of <c>xRateExt/Strings/en-US/Resources.resw</c>
/// (same name; methods take the <c>{0}</c> argument of the key). English: <see cref="EnglishPaletteTexts"/>;
/// localized: implemented in the extension over MRT (<c>Loc</c>), Lot C.
/// </summary>
public interface IPaletteTexts
{
    /// <summary>Sync texts (keys <c>Sync*</c>).</summary>
    ISyncTexts Sync { get; }

    // Existing v1 texts.

    /// <summary>Home row title ("Enter Amount...").</summary>
    string EnterAmount { get; }

    string AmountTooHigh { get; }

    string AmountError { get; }

    string CopyResult { get; }

    string CopyRate { get; }

    string CopyIsoCode { get; }

    string SupportedCurrencies { get; }

    /// <summary>Catalog header title ("Code").</summary>
    string CurrenciesHeaderTitle { get; }

    /// <summary>Catalog header subtitle ("Name · Symbol").</summary>
    string CurrenciesHeaderSubtitle { get; }

    string Settings { get; }

    string SettingsDefaultFrom { get; }

    string SettingsDefaultTo { get; }

    string SaveSettings { get; }

    string DesktopApp { get; }

    string RefreshRates { get; }

    // New phase 7 texts.

    /// <summary>Search box hint of the main page.</summary>
    string Placeholder { get; }

    string Favorites { get; }

    /// <summary>Top-level command title of the favorites page ("xRate favorites").</summary>
    string FavoritesTopLevelTitle { get; }

    string FavoritesPlaceholder { get; }

    string FavoritesEmpty { get; }

    /// <summary>"Open xRate to manage favorites" (preferences.json absent).</summary>
    string FavoritesOpenAppHint { get; }

    /// <summary>Subtitle of the source row of the favorites page.</summary>
    string FavoriteSourceSubtitle { get; }

    string CopyWithCode { get; }

    string CopyRawValue { get; }

    string CopyName { get; }

    string OpenInXRate { get; }

    string AddToFavorites { get; }

    string RemoveFromFavorites { get; }

    /// <summary>Toast after adding <paramref name="code"/>.</summary>
    string FavoriteAdded(string code);

    /// <summary>Toast after removing <paramref name="code"/>.</summary>
    string FavoriteRemoved(string code);

    /// <summary>Toast when the list already holds <paramref name="max"/> favorites.</summary>
    string FavoritesFull(int max);

    /// <summary>Toast when preferences.json cannot be edited.</summary>
    string FavoritesUnavailable { get; }

    string UnknownCurrency(string word);

    string AmbiguousCurrency(string word);

    string DivisionByZero { get; }

    string MissingRate(string code);

    string MissingTarget { get; }

    /// <summary>Subtitle of the total row of a multi-term query.</summary>
    string TotalSubtitle { get; }

    string SectionFiat { get; }

    string SectionMetals { get; }

    string SectionCrypto { get; }

    string TagFavorite { get; }

    string TagSource { get; }

    /// <summary>Subtitle of the conversion shown outside the page (fallback item).</summary>
    string FallbackSubtitle { get; }

    /// <summary>
    /// Title of the pending row while rates load, v1 "{amount} {from} to {to}" ("100 USD to EUR").
    /// Added by Lot B with an English default so that existing implementations keep compiling;
    /// resw key to add: <c>PendingConversion</c> ("{0} {1} to {2}").
    /// </summary>
    string PendingConversion(string amount, string source, string target) => $"{amount} {source} to {target}";
}
