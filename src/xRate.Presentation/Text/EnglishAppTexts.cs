using System.Globalization;
using xRate.Core.Charting;
using xRate.Core.History;
using xRate.Core.Settings;
using xRate.Core.Text;
using xRate.Presentation.Abstractions;

namespace xRate.Presentation.Text;

/// <summary>English interface texts (reference for the resw files, used by tests and as fallback).</summary>
public sealed class EnglishAppTexts : IAppTexts
{
    public static EnglishAppTexts Instance { get; } = new();

    public ISyncTexts Sync => EnglishSyncTexts.Instance;

    public string Copied => "Copied";

    public string AmountIn(string code) => $"Amount in {code}";

    public string AmountEquals(string fromAmount, string fromCode, string toAmount, string toCode) =>
        $"{fromAmount} {fromCode} equals {toAmount} {toCode}";

    public string InvalidAmount => "Invalid amount";

    public string DivisionByZero => "Can't divide by zero";

    public string InvalidExpression => "Invalid expression";

    public string AmountTooHigh => "Amount too high";

    public string EditAmount => "Edit amount";

    public string CopyAmount => "Copy amount";

    public string CopyAmountWithCode => "Copy amount and code";

    public string CopyRate => "Copy rate";

    public string FavoritesHeader => "Favorites";

    public string FavoritesCount(int count) => count.ToString(CultureInfo.InvariantCulture);

    public string FavoritesCountAccessible(int count) =>
        count == 1 ? "1 favorite" : $"{count.ToString(CultureInfo.InvariantCulture)} favorites";

    public string NoFavoritesTitle => "No favorites yet";

    public string NoFavoritesHelp => "Add a currency to convert into several at once.";

    public string FavoritesLimitReached(int max) =>
        $"You can have up to {max.ToString(CultureInfo.InvariantCulture)} favorites";

    public string FromCode(string code) => $"from {code}";

    public string FavoriteRowAccessibleName(string code, string name, string amount, string? change) =>
        string.IsNullOrEmpty(change) ? $"{code}, {name}, {amount}" : $"{code}, {name}, {amount}, {change}";

    public string ChangeAccessible(TrendDirection direction, string percent) => direction switch
    {
        TrendDirection.Up => $"up {percent}",
        TrendDirection.Down => $"down {percent}",
        _ => "unchanged"
    };

    public string CopyAmountIn(string code) => $"Copy amount in {code}";

    public string ClickToEditAmount => "Click to edit amount";

    public string HistoryChartName(string fromCode, string toCode) => $"{fromCode} to {toCode} history chart";

    public string RangeShortLabel(HistoryRange range) => range switch
    {
        HistoryRange.Week => "1W",
        HistoryRange.Month => "1M",
        HistoryRange.Year => "1Y",
        HistoryRange.FiveYears => "5Y",
        _ => throw new ArgumentOutOfRangeException(nameof(range))
    };

    public string RangeAccessibleName(HistoryRange range) => range switch
    {
        HistoryRange.Week => "1 week",
        HistoryRange.Month => "1 month",
        HistoryRange.Year => "1 year",
        HistoryRange.FiveYears => "5 years",
        _ => throw new ArgumentOutOfRangeException(nameof(range))
    };

    public string SetDefaultPair => "Set as default pair";

    public string ResetDefaultPair => "Reset to default pair";

    public string DefaultPairSaved(string fromCode, string toCode) => $"{fromCode} to {toCode} saved as default pair";

    public string DefaultPairRestored(string fromCode, string toCode) => $"Back to default pair, {fromCode} to {toCode}";

    public string DefaultPairFavoritesFull => "Can't restore the default pair: favorites are full";

    public string MoveUp => "Move up";

    public string MoveDown => "Move down";

    public string Remove => "Remove";

    public string ShowChart => "Show chart";

    public string HideChart => "Hide chart";

    public string HistoryUnavailable => "History unavailable";

    public string CompactMode => "Compact mode";

    public string CompactPinOnTop => "Pin on top";

    public string CompactUnpin => "Unpin";

    public string CompactExpand => "Expand";

    public string CompactClose => "Close";

    public string TrayOpen => "Open xRate";

    public string TrayQuit => "Quit xRate";

    public string TrayToolTip => "xRate";

    public string HotkeyStatusRegistered => "Shortcut active";

    public string HotkeyStatusConflict => "Shortcut in use by another app";

    public string HotkeyStatusFailed => "Couldn't register shortcut";

    public string HotkeyStatusOff => "Off";

    public string ModifierKeyName(HotkeyModifiers modifier) => modifier switch
    {
        HotkeyModifiers.Control => "Ctrl",
        HotkeyModifiers.Alt => "Alt",
        HotkeyModifiers.Shift => "Shift",
        HotkeyModifiers.Win => "Win",
        _ => string.Empty
    };

    public string WelcomeTitle => "Welcome to xRate";

    public string WelcomeMessage => "Pick your currency and a few favorites to convert into several at once.";

    public string WelcomeStayInTray => "Keep xRate in the notification area";

    public string WelcomeGetStarted => "Get started";

    public string WelcomeSkip => "Skip";

    public string RatingTitle => "Enjoying xRate?";

    public string RatingMessage => "A rating in the Microsoft Store helps others find it.";

    public string RatingRateNow => "Rate now";

    public string RatingLater => "Later";
}
