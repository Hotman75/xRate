using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Temporary currency row (docs/v2/RETOURS-TESTS.md §1.3): star (add to favorites) and cross (close) instead of the
/// mini curve, no Move up / Move down, accessible name suffixed with "not in favorites".
/// </summary>
public sealed partial class FavoriteRowViewModel
{
    /// <summary>True for a temporary (session-only, non-favorite) currency.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NotInFavoritesText))]
    [NotifyCanExecuteChangedFor(nameof(AddToFavoritesCommand))]
    public partial bool IsTemporary { get; private set; }

    /// <summary>Accessible name of the star: "Add USD to favorites".</summary>
    public string AddToFavoritesName => _owner.RowTexts.AddToFavoritesNamed(Code.Value);

    /// <summary>Accessible name of the cross: "Remove USD from the list".</summary>
    public string RemoveTemporaryName => _owner.RowTexts.RemoveTemporaryNamed(Code.Value);

    /// <summary>Suffix of the row's accessible name: "not in favorites" for a temporary currency, empty otherwise.</summary>
    public string NotInFavoritesText => IsTemporary ? _owner.RowTexts.NotInFavorites : string.Empty;

    /// <summary>Star of a temporary row, menu "Add to favorites": promotes the currency to the favorites.</summary>
    [RelayCommand(CanExecute = nameof(IsTemporary))]
    private void AddToFavorites() => _owner.AddToFavorites(this);
}
