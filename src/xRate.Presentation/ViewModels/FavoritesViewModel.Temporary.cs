using CommunityToolkit.Mvvm.ComponentModel;
using xRate.Core.Settings;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Board;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Temporary currencies in the list (docs/v2/RETOURS-TESTS.md §1.3): star (promote to favorites), close, limits.
/// <see cref="NoticeText"/> shows (and announces) the temporary limit reached by typing, or the favorites limit when a
/// star is refused.
/// </summary>
public sealed partial class FavoritesViewModel
{
    // Favorites limit message after a refused star; cleared once a favorite slot frees up or no temporary is left.
    private string? _favoritesNotice;
    private bool _temporaryLimitShown;

    /// <summary>Number of temporary currencies shown.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanOpenPicker))]
    public partial int TemporaryCount { get; private set; }

    /// <summary>Message under the list (limit reached); null when none.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNotice))]
    public partial string? NoticeText { get; private set; }

    /// <summary>A notice is shown.</summary>
    public bool HasNotice => NoticeText is not null;

    /// <summary>
    /// "Add currency" enabled: a favorite or a temporary currency can still be added (disabled only when favorites
    /// (<see cref="AppPreferences.MaxFavorites"/>) and temporary currencies (<see cref="TemporaryList.MaxTemporaries"/>) are full).
    /// </summary>
    public bool CanOpenPicker => Count < AppPreferences.MaxFavorites || TemporaryCount < TemporaryList.MaxTemporaries;

    /// <summary>Localized texts for the rows (accessible names of the star and the cross).</summary>
    internal IAppTexts RowTexts => _texts;

    /// <summary>
    /// Star / "Add to favorites" on a temporary row: promotes it to the end of the favorites (an edit in progress loses
    /// focus first). Announces "{code} added to favorites"; at the limit, shows and announces the favorites limit.
    /// </summary>
    public AddFavoriteResult AddToFavorites(FavoriteRowViewModel row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (!Rows.Contains(row) || !row.IsTemporary) return AddFavoriteResult.AlreadyPresent;
        if (EditingRow is { } editing) LoseFocus(editing);

        string code = row.Code.Value;
        var result = _board.AddFavorite(row.Code);
        switch (result)
        {
            case AddFavoriteResult.Added:
                _favoritesNotice = null;
                RefreshNotice();
                _announcer.Announce(_texts.FavoriteAdded(code));
                break;
            case AddFavoriteResult.LimitReached:
                _favoritesNotice = _texts.FavoritesLimitReached(AppPreferences.MaxFavorites);
                RefreshNotice();
                _announcer.Announce(_favoritesNotice);
                break;
        }
        return result;
    }

    /// <summary>Projects the temporary part of <paramref name="state"/> (count, limit notice).</summary>
    private void ApplyTemporaryState(BoardState state)
    {
        TemporaryCount = state.TemporaryCount;
        if (state.FavoriteCount < AppPreferences.MaxFavorites || state.TemporaryCount == 0) _favoritesNotice = null;

        bool limit = state.TemporaryLimitReached;
        bool announce = limit && !_temporaryLimitShown;
        _temporaryLimitShown = limit;
        RefreshNotice();
        if (announce && NoticeText is { } notice) _announcer.Announce(notice);
    }

    private void RefreshNotice() =>
        NoticeText = _temporaryLimitShown
            ? _texts.TemporaryLimitReached(TemporaryList.MaxTemporaries)
            : _favoritesNotice;
}
