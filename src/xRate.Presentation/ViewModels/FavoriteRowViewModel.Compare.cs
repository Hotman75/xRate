using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using xRate.Core.Settings;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Compare dot of a favorite row (phase 11 §3.4), shown in Compare mode only: filled with the color of the series when
/// compared, outlined otherwise; the selected row shows a locked blue dot (series 1). A click on the dot adds or removes
/// the favorite; at four series, the dots of the rows not compared are disabled (« Up to 4 currencies »). The rest of the
/// row keeps selecting it (series 1). State set by <see cref="FavoritesViewModel"/>.
/// </summary>
public sealed partial class FavoriteRowViewModel
{
    /// <summary>The list is in Compare mode: the dot is shown.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CompareMenuText))]
    public partial bool IsCompareMode { get; private set; }

    /// <summary>
    /// Series of the row in the Compare chart: 0 = not shown, 1 = selected favorite (locked), 2 to 4 = compared, color by
    /// rank. Always 0 outside Compare mode.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCompared), nameof(IsCompareLocked), nameof(CompareMenuText))]
    public partial int CompareSlot { get; private set; }

    /// <summary>The dot is enabled (not the selected row, not disabled by the limit, preferences writable).</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ToggleCompareCommand))]
    public partial bool CanToggleCompare { get; private set; }

    /// <summary>Four series are shown and this row is not one of them: dot disabled, tooltip « Up to 4 currencies ».</summary>
    [ObservableProperty]
    public partial bool IsCompareLimitReached { get; private set; }

    /// <summary>The row is a compared series (2 to 4): dot checked.</summary>
    public bool IsCompared => CompareSlot >= 2;

    /// <summary>The row is series 1 (selected favorite): locked blue dot.</summary>
    public bool IsCompareLocked => CompareSlot == 1;

    /// <summary>Accessible name of the dot toggle button: « Compare USD ».</summary>
    public string CompareToggleName => _owner.Texts.CompareToggleName(Code.Value);

    /// <summary>Row menu entry in Compare mode: « Remove from comparison » when compared, else « Add to comparison ».</summary>
    public string CompareMenuText => IsCompared ? _owner.Texts.RemoveFromComparison : _owner.Texts.AddToComparison;

    /// <summary>« Up to 4 currencies ».</summary>
    public string CompareLimitText => _owner.Texts.CompareLimitReached(ComparisonSelection.MaxSeries);

    /// <summary>Click on the dot (or the row menu entry): adds or removes the favorite from the comparison.</summary>
    [RelayCommand(CanExecute = nameof(CanToggleCompare), AllowConcurrentExecutions = true)]
    private Task ToggleCompareAsync() => _owner.ToggleCompareAsync(this);

    /// <summary>Compare state computed by the list.</summary>
    /// <param name="isCompareMode">Compare mode shown.</param>
    /// <param name="slot">Series of the row (0 to 4).</param>
    /// <param name="canAdd">Fewer than four series are shown.</param>
    /// <param name="canWrite">Choices can be saved.</param>
    internal void SetCompare(bool isCompareMode, int slot, bool canAdd, bool canWrite)
    {
        int s = isCompareMode ? Math.Clamp(slot, 0, ComparisonSelection.MaxSeries) : 0;
        IsCompareMode = isCompareMode;
        CompareSlot = s;
        CanToggleCompare = isCompareMode && canWrite && s != 1 && (s >= 2 || canAdd);
        IsCompareLimitReached = isCompareMode && s == 0 && !canAdd;
    }
}
