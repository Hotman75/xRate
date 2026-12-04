using CommunityToolkit.Mvvm.ComponentModel;
using xRate.Core.Settings;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Compare color dot of a row (docs/v2/RETOURS-TESTS.md §1.2, D6), shown in Compare mode only: a non-interactive marker
/// with the color of the curve of the row (8 px disc after the code), nothing when the curve is off. Curves are turned on
/// or off only with the chips of the chart; a click on the row keeps selecting it. State set by
/// <see cref="FavoritesViewModel"/>.
/// </summary>
public sealed partial class FavoriteRowViewModel
{
    /// <summary>The list is in Compare mode: the dot may be shown.</summary>
    [ObservableProperty]
    public partial bool IsCompareMode { get; private set; }

    /// <summary>
    /// Rank of the curve of the row among the active ones (1 to 4, color as <see cref="CompareChipViewModel.Slot"/>);
    /// 0 = curve off. Always 0 outside Compare mode.
    /// </summary>
    [ObservableProperty]
    public partial int CompareSlot { get; private set; }

    /// <summary>Compare state computed by the list.</summary>
    /// <param name="isCompareMode">Compare mode shown.</param>
    /// <param name="slot">Rank of the curve of the row (0 to 4).</param>
    internal void SetCompare(bool isCompareMode, int slot)
    {
        IsCompareMode = isCompareMode;
        CompareSlot = isCompareMode ? Math.Clamp(slot, 0, ComparisonSelection.MaxSeries) : 0;
    }
}
