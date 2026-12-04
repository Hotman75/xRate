using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using xRate.Core.Settings;
using xRate.Presentation.Abstractions;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// One chip under the Compare chart (docs/v2/RETOURS-TESTS.md §1.2), one per currency shown (favorites and temporary
/// currencies, source excluded), in list order: the only way to turn a curve on or off. Active: dot of the color of its
/// curve, code and value (<see cref="Series"/>); inactive: code only. Beyond <see cref="ComparisonSelection.MaxSeries"/>
/// active curves, the inactive chips are disabled (<see cref="CanToggle"/> false, <see cref="HelpText"/> explains why).
/// The last active chip stays enabled but its click is refused (<see cref="IsLocked"/>, « At least one curve stays on. »):
/// the view gives <c>IsChecked</c> back after the click. State set by <see cref="ChartViewModel"/>, synchronized in place
/// by code. UI thread only.
/// </summary>
public sealed partial class CompareChipViewModel : ObservableObject
{
    private readonly IAppTexts _texts;
    private readonly Func<string, Task> _toggle;

    internal CompareChipViewModel(string code, IAppTexts texts, Func<string, Task> toggle)
    {
        Code = code ?? throw new ArgumentNullException(nameof(code));
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        _toggle = toggle ?? throw new ArgumentNullException(nameof(toggle));
        AccessibleName = code;
    }

    /// <summary>Currency code ("USD"); identity of the chip.</summary>
    public string Code { get; }

    /// <summary>The curve of this currency is shown (toggle checked).</summary>
    [ObservableProperty]
    public partial bool IsActive { get; private set; }

    /// <summary>Rank of the curve among the active ones, 1 to 4 (color), as <see cref="ComparisonSeriesViewModel.Slot"/>; 0 when inactive.</summary>
    [ObservableProperty]
    public partial int Slot { get; private set; }

    /// <summary>
    /// The chip is enabled: preferences writable, and active or fewer than <see cref="ComparisonSelection.MaxSeries"/>
    /// active curves. True for the last active chip too (its click is refused, see <see cref="IsLocked"/>).
    /// </summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ToggleCommand))]
    public partial bool CanToggle { get; private set; }

    /// <summary>Last active curve: it cannot be turned off (tooltip <see cref="HelpText"/>).</summary>
    [ObservableProperty]
    public partial bool IsLocked { get; private set; }

    /// <summary>Slot of the Compare chart drawing this curve (value, loading, unavailable); null when inactive.</summary>
    [ObservableProperty]
    public partial ComparisonSeriesViewModel? Series { get; private set; }

    /// <summary>Accessible name: code and value of the curve when active ("USD, +1.20%"), else the code.</summary>
    [ObservableProperty]
    public partial string AccessibleName { get; private set; }

    /// <summary>
    /// Tooltip and help text: « At least one curve stays on. » for the last active chip, « Up to 4 curves at a time… »
    /// for a chip disabled by the limit, else empty.
    /// </summary>
    [ObservableProperty]
    public partial string HelpText { get; private set; } = string.Empty;

    /// <summary>Turns the curve on or off (refused for the last active curve and beyond the limit).</summary>
    [RelayCommand(CanExecute = nameof(CanToggle), AllowConcurrentExecutions = true)]
    private Task ToggleAsync() => CanToggle ? _toggle(Code) : Task.CompletedTask;

    /// <summary>State computed by the chart.</summary>
    /// <param name="slot">Rank among the active curves (1 to 4), 0 when inactive.</param>
    /// <param name="activeCount">Number of active curves.</param>
    /// <param name="canWrite">Choices can be saved.</param>
    /// <param name="series">Slot of the Compare chart for an active curve; ignored when inactive.</param>
    internal void Update(int slot, int activeCount, bool canWrite, ComparisonSeriesViewModel? series)
    {
        bool active = slot > 0;
        bool limited = !active && activeCount >= ComparisonSelection.MaxSeries;
        IsActive = active;
        Slot = active ? Math.Min(slot, ComparisonSelection.MaxSeries) : 0;
        CanToggle = canWrite && !limited;
        IsLocked = active && activeCount <= 1;
        AttachSeries(active ? series : null);
        HelpText = IsLocked
            ? _texts.CompareLastCurveHint
            : limited ? _texts.CompareLimitHint(ComparisonSelection.MaxSeries) : string.Empty;
        RefreshAccessibleName();
    }

    /// <summary>Chip removed from the list: stops following its series.</summary>
    internal void Detach() => AttachSeries(null);

    private void AttachSeries(ComparisonSeriesViewModel? series)
    {
        if (ReferenceEquals(series, Series)) return;
        if (Series is { } previous) previous.PropertyChanged -= OnSeriesPropertyChanged;
        Series = series;
        if (series is not null) series.PropertyChanged += OnSeriesPropertyChanged;
    }

    private void OnSeriesPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ComparisonSeriesViewModel.AccessibleName) or nameof(ComparisonSeriesViewModel.Code) or null)
        {
            RefreshAccessibleName();
        }
    }

    private void RefreshAccessibleName() =>
        AccessibleName = IsActive && Series is { AccessibleName.Length: > 0 } series
            && string.Equals(series.Code, Code, StringComparison.OrdinalIgnoreCase)
                ? series.AccessibleName
                : Code;
}
