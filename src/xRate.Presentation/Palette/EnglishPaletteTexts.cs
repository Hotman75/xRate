using xRate.Core.Text;

namespace xRate.Presentation.Palette;

/// <summary>
/// English palette texts: v1 strings kept verbatim, new ones identical to <c>xRateExt/Strings/en-US/Resources.resw</c>.
/// </summary>
public sealed class EnglishPaletteTexts : IPaletteTexts
{
    public static EnglishPaletteTexts Instance { get; } = new();

    public ISyncTexts Sync => EnglishSyncTexts.Instance;

    public string EnterAmount => "Enter Amount...";

    public string AmountTooHigh => "Amount too high";

    public string AmountError => "Amount Error";

    public string CopyResult => "Copy Result";

    public string CopyRate => "Copy Rate";

    public string CopyIsoCode => "Copy ISO Code";

    public string SupportedCurrencies => "Supported Currencies";

    public string CurrenciesHeaderTitle => "Code";

    public string CurrenciesHeaderSubtitle => "Name · Symbol";

    public string Settings => "Settings";

    public string SettingsDefaultFrom => "Default 'From' Currency";

    public string SettingsDefaultTo => "Default 'To' Currency";

    public string SaveSettings => "Save Settings";

    public string DesktopApp => "Desktop App";

    public string RefreshRates => "Refresh rates";

    public string Placeholder => "Amount and currencies (e.g. 100 usd to eur, 1 btc)";

    public string Favorites => "Favorites";

    public string FavoritesTopLevelTitle => "xRate favorites";

    public string FavoritesPlaceholder => "Amount, optionally a currency (e.g. 250 gbp)";

    public string FavoritesEmpty => "No favorites yet";

    public string FavoritesOpenAppHint => "Open xRate to manage favorites";

    public string FavoriteSourceSubtitle => "Favorites source currency";

    public string CopyWithCode => "Copy with code";

    public string CopyRawValue => "Copy raw value";

    public string CopyName => "Copy name";

    public string OpenInXRate => "Open in xRate";

    public string AddToFavorites => "Add to favorites";

    public string RemoveFromFavorites => "Remove from favorites";

    public string FavoriteAdded(string code) => $"{code} added to favorites";

    public string FavoriteRemoved(string code) => $"{code} removed from favorites";

    public string FavoritesFull(int max) => $"Favorites are full ({max})";

    public string FavoritesUnavailable => "Favorites unavailable — open xRate first";

    public string UnknownCurrency(string word) => $"Unknown currency “{word}”";

    public string AmbiguousCurrency(string word) => $"“{word}” is ambiguous — use a currency code";

    public string DivisionByZero => "Can't divide by zero";

    public string MissingRate(string code) => $"No rate available for {code}";

    public string MissingTarget => "Add a target currency (e.g. to eur)";

    public string TotalSubtitle => "Total";

    public string SectionFiat => "Fiat";

    public string SectionMetals => "Metals";

    public string SectionCrypto => "Crypto";

    public string TagFavorite => "Favorite";

    public string TagSource => "Source";

    public string FallbackSubtitle => "xRate conversion";

    // ---------- Phase 7b ----------

    public string TagFee(string percent) => $"incl. {percent}% fee";

    public string TagCustomRate => "custom rate";

    public string TagRateOf(string date) => $"rate of {date}";

    public string RatesOf(string date) => $"Rates of {date}";

    public string DateInFuture => "Date is in the future";

    public string NoRatesBefore => "No rates before Jan 4, 1999";

    public string NoRateForOn(string code, string date) => $"No rate for {code} on {date}";

    public string InvalidDate => "Invalid date";

    public string PastDatesNotSupported => "Past dates aren't supported here";
}
