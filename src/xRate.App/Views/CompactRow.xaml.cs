using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using xRate.Core.Charting;
using xRate.Presentation.ViewModels;

namespace xRate.App.Views;

/// <summary>
/// One row of the compact window list (R5): flag, code, converted amount, 7-day change; click copies the amount.
/// The target row (<see cref="CompactRowViewModel.IsTarget"/>) is highlighted and keeps the AutomationIds of the
/// former main line (<c>CompactCopyButton</c>, <c>TargetAmountText</c>, used by tools/ui/scenarios/07-compact.psd1);
/// the other rows use <c>CompactRowCopyButton</c> / <c>CompactRowAmountText</c>.
/// PropertyChanged is followed only while the row is loaded (recycled by the ItemsRepeater).
/// </summary>
public sealed partial class CompactRow : UserControl
{
    private CompactRowViewModel? _viewModel;
    private CompactRowViewModel? _observed;

    public CompactRow()
    {
        InitializeComponent();
        Loaded += OnRowLoaded;
        Unloaded += OnRowUnloaded;
    }

    /// <summary>Row bound with compiled x:Bind (set by the list item template).</summary>
    public CompactRowViewModel? ViewModel
    {
        get => _viewModel;
        set
        {
            if (ReferenceEquals(_viewModel, value)) return;
            _viewModel = value;
            Observe(IsLoaded ? value : null);
            Bindings?.Update();
            SyncAll();
        }
    }

    /// <summary>Copy button of the row: its only focusable element (keyboard navigation of CompactView).</summary>
    public Control FocusTarget => CopyButton;

    /// <summary>Gives the keyboard focus to the row (its copy button).</summary>
    public bool FocusRow(FocusState state) => CopyButton.Focus(state);

    private void OnRowLoaded(object sender, RoutedEventArgs e)
    {
        if (ReferenceEquals(_observed, _viewModel)) return;
        Observe(_viewModel);
        SyncAll();
    }

    private void OnRowUnloaded(object sender, RoutedEventArgs e)
    {
        if (IsLoaded) return;
        Observe(null);
    }

    private void Observe(CompactRowViewModel? viewModel)
    {
        if (ReferenceEquals(_observed, viewModel)) return;
        if (_observed is not null) _observed.PropertyChanged -= OnViewModelPropertyChanged;
        _observed = viewModel;
        if (viewModel is not null) viewModel.PropertyChanged += OnViewModelPropertyChanged;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(CompactRowViewModel.Trend):
                UpdateTrendState();
                break;
            case nameof(CompactRowViewModel.IsTarget):
                UpdateTargetState();
                break;
            case null or "":
                SyncAll();
                break;
        }
    }

    private void SyncAll()
    {
        string code = _viewModel?.Code.Value ?? string.Empty;
        Flag.Code = code;
        CodeText.Text = code;
        UpdateTrendState();
        UpdateTargetState();
    }

    private void UpdateTrendState() =>
        VisualStateManager.GoToState(this, _viewModel?.Trend switch
        {
            TrendDirection.Up => nameof(TrendUp),
            TrendDirection.Down => nameof(TrendDown),
            _ => nameof(TrendFlat),
        }, false);

    private void UpdateTargetState()
    {
        bool isTarget = _viewModel?.IsTarget == true;
        VisualStateManager.GoToState(this, isTarget ? nameof(Target) : nameof(NotTarget), false);
        AutomationProperties.SetAutomationId(CopyButton, isTarget ? "CompactCopyButton" : "CompactRowCopyButton");
        AutomationProperties.SetAutomationId(AmountText, isTarget ? "TargetAmountText" : "CompactRowAmountText");
    }
}
