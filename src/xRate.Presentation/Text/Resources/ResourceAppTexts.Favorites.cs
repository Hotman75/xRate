using xRate.Core.Charting;
using xRate.Core.Settings;

namespace xRate.Presentation.Text.Resources;

/// <summary>Favorites section and rows.</summary>
public sealed partial class ResourceAppTexts
{
    public string FavoritesHeader => Text.Get(nameof(FavoritesHeader), _english.FavoritesHeader);

    /// <summary>The number alone, in the culture of the texts (no resw entry).</summary>
    public string FavoritesCount(int count) => Number(count);

    public string FavoritesCountAccessible(int count) =>
        Text.Plural(nameof(FavoritesCountAccessible), count, () => _english.FavoritesCountAccessible(count));

    public string NoFavoritesTitle => Text.Get(nameof(NoFavoritesTitle), _english.NoFavoritesTitle);

    public string NoFavoritesHelp => Text.Get(nameof(NoFavoritesHelp), _english.NoFavoritesHelp);

    public string FavoritesLimitReached(int max) =>
        Text.Format(nameof(FavoritesLimitReached), () => _english.FavoritesLimitReached(max), Number(max));

    public string TemporaryLimitReached(int max) =>
        Text.Format(nameof(TemporaryLimitReached), () => _english.TemporaryLimitReached(max), Number(max));

    public string AddToFavoritesNamed(string code) =>
        Text.Format(nameof(AddToFavoritesNamed), () => _english.AddToFavoritesNamed(code), code);

    public string RemoveTemporaryNamed(string code) =>
        Text.Format(nameof(RemoveTemporaryNamed), () => _english.RemoveTemporaryNamed(code), code);

    public string NotInFavorites => Text.Get(nameof(NotInFavorites), _english.NotInFavorites);

    public string FavoriteAdded(string code) =>
        Text.Format(nameof(FavoriteAdded), () => _english.FavoriteAdded(code), code);

    public string QuickTableName(string fromCode, string toCode) =>
        Text.Format(nameof(QuickTableName), () => _english.QuickTableName(fromCode, toCode), fromCode, toCode);

    public string FavoriteRowAccessibleName(string code, string name, string amount, string? change) =>
        string.IsNullOrEmpty(change)
            ? Text.Format("FavoriteRowAccessibleName_NoChange",
                () => _english.FavoriteRowAccessibleName(code, name, amount, change), code, name, amount)
            : Text.Format(nameof(FavoriteRowAccessibleName),
                () => _english.FavoriteRowAccessibleName(code, name, amount, change), code, name, amount, change);

    public string ChangeAccessible(TrendDirection direction, string percent)
    {
        string key = direction switch
        {
            TrendDirection.Up => "ChangeAccessible_Up",
            TrendDirection.Down => "ChangeAccessible_Down",
            _ => "ChangeAccessible_Flat",
        };
        return Text.Format(key, () => _english.ChangeAccessible(direction, percent), percent);
    }

    public string TrendChangeOver(string change, TrendPeriod period)
    {
        string key = period switch
        {
            TrendPeriod.Month => "TrendChangeOver_Month",
            TrendPeriod.ThreeMonths => "TrendChangeOver_ThreeMonths",
            TrendPeriod.Year => "TrendChangeOver_Year",
            _ => "TrendChangeOver_Week",
        };
        return Text.Format(key, () => _english.TrendChangeOver(change, period), change);
    }

    public string CopyAmountIn(string code) => Text.Format(nameof(CopyAmountIn), () => _english.CopyAmountIn(code), code);

    public string MoveUp => Text.Get(nameof(MoveUp), _english.MoveUp);

    public string MoveDown => Text.Get(nameof(MoveDown), _english.MoveDown);

    public string Remove => Text.Get(nameof(Remove), _english.Remove);
}
