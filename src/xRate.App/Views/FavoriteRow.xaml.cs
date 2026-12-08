using System;
using System.ComponentModel;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;
using xRate.Core.Charting;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Text;
using xRate.Presentation.ViewModels;

namespace xRate.App.Views;

/// <summary>
/// One favorite row (content of a ListViewItem of <see cref="FavoritesSection"/>). Gestures handled here
///: click on the amount of the already selected row = TapAmount, double-click = edit;
/// in the edit field TextChanged → UpdateEditText, Enter → Commit, Escape → Cancel, LostFocus → LoseFocus.
/// Selection, ↑↓, F2 / Enter, digits, Delete and Ctrl+C are handled by the section (list keyboard).
/// The section calls <see cref="AttachContainer"/> so the row can name its ListViewItem
/// (AutomationId <c>FavoriteRow_{CODE}</c>) and carry the context menu.
/// </summary>
public sealed partial class FavoriteRow : UserControl
{
    // Gap between the baseline of the amount digits and the dotted edit underline.
    private const double AffordanceBaselineGap = 2;

    private readonly FavoriteRowMenu _menu = new();
    private FavoriteRowViewModel? _viewModel;
    private FavoriteRowViewModel? _observed; // PropertyChanged followed while loaded (Loaded / Unloaded)
    private IAppTexts _texts = EnglishAppTexts.Instance;
    private ListViewItem? _container;
    private bool _isPointerOver;
    private bool _isPointerOverAmount;
    private bool _amountPressWasSelected;
    private bool _syncingText;
    private bool _editBoxHadFocus;

    public FavoriteRow()
    {
        InitializeComponent();
        EditTipText.Text = _texts.ClickToEditAmount;
        if (EditBox.ContextFlyout is { } flyout) flyout.Closed += OnEditFlyoutClosed;
        if (EditBox.SelectionFlyout is { } selection) selection.Closed += OnEditFlyoutClosed;
        Loaded += OnRowLoaded;
        Unloaded += OnRowUnloaded;
        Loaded += OnCompareLoaded;
        Unloaded += OnCompareUnloaded;
    }

    /// <summary>Row bound with compiled x:Bind (set by the list item template).</summary>
    public FavoriteRowViewModel? ViewModel
    {
        get => _viewModel;
        set
        {
            if (ReferenceEquals(_viewModel, value)) return;
            _viewModel = value;
            // Recycled row: the previous ViewModel is let go at once, the new one followed while the row is loaded.
            Observe(IsLoaded ? value : null);
            _menu.ViewModel = value;
            _editBoxHadFocus = false;
            Bindings?.Update();
            SyncAll();
        }
    }

    /// <summary>Dynamic texts (accessible names, edit tooltip); English until the section passes its own.</summary>
    public IAppTexts Texts
    {
        get => _texts;
        set
        {
            _texts = value ?? EnglishAppTexts.Instance;
            EditTipText.Text = _texts.ClickToEditAmount;
            UpdateAutomation();
            UpdateEditError();
        }
    }

    /// <summary>Context menu of the row (also the ContextFlyout of its ListViewItem).</summary>
    public FavoriteRowMenu Menu => _menu;

    /// <summary>Links the row to its list container: AutomationId, accessible name and context menu.</summary>
    internal void AttachContainer(ListViewItem container)
    {
        _container = container;
        container.ContextFlyout = _menu;
        UpdateAutomation();
    }

    /// <summary>
    /// After an edit ended (FavoritesViewModel.EditEnded): gives the focus back to the row when the edit field
    /// had it (Enter, Escape), never when the user had already moved elsewhere (focus lost).
    /// </summary>
    internal bool RestoreFocusAfterEdit(bool focus)
    {
        bool hadFocus = _editBoxHadFocus;
        _editBoxHadFocus = false;
        return focus && hadFocus && _container is not null && _container.Focus(FocusState.Keyboard);
    }

    // ---------- ViewModel → view ----------

    /// <summary>
    /// Loaded (again, e.g. after the list recycled or re-realized the row): follows the current ViewModel and catches
    /// up with what changed while unloaded. The edit field keeps its focus and selection when its state did not change.
    /// </summary>
    private void OnRowLoaded(object sender, RoutedEventArgs e)
    {
        if (ReferenceEquals(_observed, _viewModel)) return;
        Observe(_viewModel);
        if ((_viewModel?.IsEditing == true) != (EditBox.Visibility == Visibility.Visible)) UpdateEditState();
        else if (_viewModel is { IsEditing: true } row && EditBox.Text != row.EditText) SetEditText(row.EditText);
        UpdateCopyButton();
        UpdateAffordance();
        UpdateTrendState();
        UpdateAutomation();
        UpdateEditError();
        // UpdateCompare: run by OnCompareLoaded.
    }

    /// <summary>
    /// Unloaded: no PropertyChanged subscription outlives the row's presence in the tree. A late Unloaded (row moved
    /// in the list: Loaded of the reinsertion arrives first) is ignored while the row is still loaded.
    /// </summary>
    private void OnRowUnloaded(object sender, RoutedEventArgs e)
    {
        if (IsLoaded) return;
        Observe(null);
    }

    /// <summary>Follows the PropertyChanged of <paramref name="viewModel"/> only (null: none).</summary>
    private void Observe(FavoriteRowViewModel? viewModel)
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
            case nameof(FavoriteRowViewModel.IsEditing):
                UpdateEditState();
                break;
            case nameof(FavoriteRowViewModel.IsSelected):
                UpdateCopyButton();
                UpdateAffordance();
                break;
            case nameof(FavoriteRowViewModel.Rate):
                UpdateAffordance();
                break;
            case nameof(FavoriteRowViewModel.Trend):
                UpdateTrendState();
                UpdateAutomation();
                break;
            case nameof(FavoriteRowViewModel.AmountText):
            case nameof(FavoriteRowViewModel.ChangeText):
            case nameof(FavoriteRowViewModel.ChangePeriod):
            case nameof(FavoriteRowViewModel.Currency):
                UpdateAutomation();
                break;
            case nameof(FavoriteRowViewModel.IsTemporary):
                UpdateAutomation();
                break;
            case nameof(FavoriteRowViewModel.IsCompareMode):
            case nameof(FavoriteRowViewModel.CompareSlot):
                UpdateCompare();
                break;
            case nameof(FavoriteRowViewModel.HasEditError):
                UpdateEditError();
                break;
            case nameof(FavoriteRowViewModel.EditText):
                if (_viewModel is { IsEditing: true } row && EditBox.Text != row.EditText) SetEditText(row.EditText);
                break;
        }
    }

    private void SyncAll()
    {
        UpdateEditState();
        UpdateCopyButton();
        UpdateTrendState();
        UpdateAutomation();
        UpdateEditError();
        UpdateCompare();
    }

    private void UpdateEditState()
    {
        if (_viewModel is { IsEditing: true } row)
        {
            SetEditText(row.EditText);
            AmountArea.Visibility = Visibility.Collapsed;
            EditBox.Visibility = Visibility.Visible;
            FocusEditBox();
        }
        else
        {
            // Read before collapsing: the focus is lost as soon as the field disappears.
            if (EditBox.Visibility == Visibility.Visible)
                _editBoxHadFocus = EditBox.FocusState != FocusState.Unfocused;
            EditBox.Visibility = Visibility.Collapsed;
            AmountArea.Visibility = Visibility.Visible;
        }
        UpdateEditError();
        UpdateAffordance();
    }

    private void SetEditText(string text)
    {
        _syncingText = true;
        try
        {
            EditBox.Text = text ?? string.Empty;
        }
        finally
        {
            _syncingText = false;
        }
    }

    private void FocusEditBox()
    {
        if (EditBox.Focus(FocusState.Programmatic))
        {
            ApplyEditSelection();
            return;
        }
        // Field just made visible (template not applied yet): try again after layout.
        DispatcherQueue?.TryEnqueue(() =>
        {
            if (_viewModel is not { IsEditing: true }) return;
            EditBox.Focus(FocusState.Programmatic);
            ApplyEditSelection();
        });
    }

    private void ApplyEditSelection()
    {
        if (_viewModel?.SelectAllOnEdit == true) EditBox.SelectAll();
        else EditBox.Select(EditBox.Text.Length, 0);
    }

    /// <summary>
    /// Shows the copy button on hover or selection. It always keeps its place in the layout (nothing moves under the
    /// pointer): hidden = transparent, not clickable, not a tab stop and out of the accessibility tree.
    /// </summary>
    private void UpdateCopyButton()
    {
        bool shown = _viewModel is not null && (_viewModel.IsSelected || _isPointerOver);
        CopyButton.Opacity = shown ? 1 : 0;
        CopyButton.IsHitTestVisible = shown;
        CopyButton.IsTabStop = shown;
        AutomationProperties.SetAccessibilityView(CopyButton, shown ? AccessibilityView.Control : AccessibilityView.Raw);
    }

    /// <summary>Edit affordance of the selected row: dotted underline, I-beam cursor, "Click to edit amount" tooltip.</summary>
    private void UpdateAffordance()
    {
        bool editable = _viewModel is { IsSelected: true, IsEditing: false, IsEditable: true };
        EditAffordance.Visibility = editable && _isPointerOver ? Visibility.Visible : Visibility.Collapsed;
        ProtectedCursor = editable && _isPointerOverAmount ? InputSystemCursor.Create(InputSystemCursorShape.IBeam) : null;
        ToolTipService.SetToolTip(AmountArea, editable ? EditTip : null);
    }

    private void UpdateTrendState() =>
        VisualStateManager.GoToState(this, _viewModel?.Trend switch
        {
            TrendDirection.Up => nameof(TrendUp),
            TrendDirection.Down => nameof(TrendDown),
            _ => nameof(TrendFlat),
        }, useTransitions: false);

    private void UpdateEditError()
    {
        bool error = _viewModel is { IsEditing: true, HasEditError: true };
        EditErrorBorder.Visibility = error ? Visibility.Visible : Visibility.Collapsed;
        AutomationProperties.SetHelpText(EditBox, error ? _texts.InvalidAmount : string.Empty);
    }

    private void UpdateAutomation()
    {
        if (_viewModel is not { } row) return;
        string code = row.Code.Value;
        AutomationProperties.SetAutomationId(CopyButton, "RowCopyButton_" + code);
        AutomationProperties.SetName(CopyButton, _texts.CopyAmountIn(code));
        UpdateTemporaryAutomation();
        // Change with its period ("up 0.4 % over 1 month", Settings "Trend period"): accessible name and tooltip.
        string? change = string.IsNullOrEmpty(row.ChangeText)
            ? null
            : _texts.TrendChangeOver(_texts.ChangeAccessible(row.Trend, row.ChangeText), row.ChangePeriod);
        ToolTipService.SetToolTip(ChangeText, change);
        ToolTipService.SetToolTip(SparklineControl, change);
        if (_container is null) return;
        AutomationProperties.SetAutomationId(_container, "FavoriteRow_" + code);
        string name = _texts.FavoriteRowAccessibleName(code, row.Currency.Name, row.AmountText, change);
        AutomationProperties.SetName(_container, row.IsTemporary ? name + ", " + row.NotInFavoritesText : name);
    }

    // ---------- Pointer gestures ----------

    private void OnPointerEntered(object sender, PointerRoutedEventArgs e)
    {
        _isPointerOver = true;
        UpdateCopyButton();
        UpdateAffordance();
    }

    private void OnPointerExited(object sender, PointerRoutedEventArgs e)
    {
        _isPointerOver = false;
        _isPointerOverAmount = false;
        UpdateCopyButton();
        UpdateAffordance();
    }

    private void OnAmountPointerEntered(object sender, PointerRoutedEventArgs e)
    {
        _isPointerOverAmount = true;
        UpdateAffordance();
    }

    private void OnAmountPointerExited(object sender, PointerRoutedEventArgs e)
    {
        _isPointerOverAmount = false;
        UpdateAffordance();
    }

    // The ListViewItem selects on press / release, before Tapped: the state before the press decides.
    private void OnAmountPointerPressed(object sender, PointerRoutedEventArgs e) =>
        _amountPressWasSelected = _viewModel?.IsSelected == true;

    private void OnAmountTapped(object sender, TappedRoutedEventArgs e)
    {
        if (_viewModel is not { IsEditing: false } row || !_amountPressWasSelected) return;
        _amountPressWasSelected = false;
        row.TapAmount();
        e.Handled = true;
    }

    private void OnDoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        if (_viewModel is not { IsEditing: false } row) return; // double-click inside the field selects a word
        if (IsWithin(e.OriginalSource as DependencyObject, CopyButton)) return;
        if (IsOnTemporaryActions(e.OriginalSource as DependencyObject)) return;
        if (row.BeginEditCommand.CanExecute(null)) row.BeginEditCommand.Execute(null);
        e.Handled = true;
    }

    /// <summary>
    /// Dotted underline as wide as the amount and <see cref="AffordanceBaselineGap"/> under the baseline of its digits
    /// (inside the text line box: nothing in the gap above the change).
    /// </summary>
    private void OnAmountTextSizeChanged(object sender, SizeChangedEventArgs e)
    {
        EditAffordance.X2 = e.NewSize.Width;
        double baseline = AmountText.BaselineOffset;
        double bottom = baseline > 0 ? e.NewSize.Height - baseline - AffordanceBaselineGap - EditAffordance.StrokeThickness : 0;
        // Negative left margin: the line (up to one pixel wider than its X2) never widens the amount area.
        EditAffordance.Margin = new Thickness(-2, 0, 0, Math.Max(0, bottom));
    }

    // ---------- Edit field ----------

    private void OnEditTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_syncingText || _viewModel is not { IsEditing: true } row) return;
        row.UpdateEditText(EditBox.Text);
    }

    private void OnEditKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (_viewModel is not { IsEditing: true } row) return;
        switch (e.Key)
        {
            case VirtualKey.Enter:
                row.CommitEditCommand.Execute(null);
                e.Handled = true;
                break;
            case VirtualKey.Escape:
                row.CancelEditCommand.Execute(null);
                e.Handled = true;
                break;
        }
    }

    private void OnEditLostFocus(object sender, RoutedEventArgs e)
    {
        if (_viewModel is not { IsEditing: true } row) return;
        // The field's own context / selection menu takes the focus: the edit goes on.
        if (EditBox.ContextFlyout?.IsOpen == true || EditBox.SelectionFlyout?.IsOpen == true) return;
        row.LoseFocus();
    }

    private void OnEditFlyoutClosed(object? sender, object e) =>
        DispatcherQueue?.TryEnqueue(() =>
        {
            if (_viewModel is { IsEditing: true } row && EditBox.FocusState == FocusState.Unfocused) row.LoseFocus();
        });

    private static bool IsWithin(DependencyObject? element, DependencyObject ancestor)
    {
        for (var current = element; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (ReferenceEquals(current, ancestor)) return true;
        }
        return false;
    }
}
