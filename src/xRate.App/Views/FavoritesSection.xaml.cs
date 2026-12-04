using System;
using System.Collections.Specialized;
using System.ComponentModel;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.System;
using Windows.UI.Core;
using xRate.App.Controls;
using xRate.Core.Settings;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Text;
using xRate.Presentation.ViewModels;

namespace xRate.App.Views;

/// <summary>
/// Favorites section (3.3, 3.5): header (title, counter, "Add currency"), virtualized list, empty state.
/// List keyboard (PreviewKeyDown, so the ListView never moves the selection behind the edit field's back):
/// ↑↓ = SelectPrevious / SelectNext, F2 / Enter = EditSelected, digit = EditSelected(digit), Delete = RemoveSelected,
/// Ctrl+C = CopyShortcut (selection of the edit field while editing). ↑↓ are swallowed while editing.
/// Selection is synchronized by code with <see cref="FavoritesViewModel.SelectedRow"/> (survives Rows.Move);
/// the ListViewItem selection indicator is the accent bar. <see cref="FavoritesViewModel.EditEnded"/> gives the focus
/// back to the row when the edit field had it.
/// </summary>
public sealed partial class FavoritesSection : UserControl
{
    private FavoritesViewModel? _viewModel;
    private IAppTexts _texts = EnglishAppTexts.Instance;
    private bool _syncingSelection;

    public FavoritesSection()
    {
        InitializeComponent();
        if (!AnimationPreference.IsEnabled) FavoritesList.ItemContainerTransitions = new TransitionCollection();
        FavoritesNoticeText.SizeChanged += OnNoticeSizeChanged;
    }

    /// <summary>Only a new height matters: a width-only change (horizontal window resize) never re-fits the window.</summary>
    private void OnNoticeSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (e.NewSize.Height != e.PreviousSize.Height) NoticeHeightChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>"Add currency" clicked: the host opens the currency picker in "add a favorite" mode.</summary>
    public event EventHandler? AddRequested;

    /// <summary>RETOURS-TESTS §7 R1: the notice line under the list was laid out with a new height (the host relayouts).</summary>
    public event EventHandler? NoticeHeightChanged;

    /// <summary>Height of the notice line under the list, margin included; 0 while hidden.</summary>
    public double NoticeHeight =>
        FavoritesNoticeText.Visibility == Visibility.Visible
            ? FavoritesNoticeText.ActualHeight + FavoritesNoticeText.Margin.Top + FavoritesNoticeText.Margin.Bottom
            : 0;

    /// <summary>ViewModel bound with compiled x:Bind.</summary>
    public FavoritesViewModel? ViewModel
    {
        get => _viewModel;
        set
        {
            if (ReferenceEquals(_viewModel, value)) return;
            if (_viewModel is not null)
            {
                _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
                _viewModel.EditEnded -= OnEditEnded;
                _viewModel.Rows.CollectionChanged -= OnRowsChanged;
            }
            _viewModel = value;
            if (_viewModel is not null)
            {
                _viewModel.PropertyChanged += OnViewModelPropertyChanged;
                _viewModel.EditEnded += OnEditEnded;
                _viewModel.Rows.CollectionChanged += OnRowsChanged;
            }
            Bindings?.Update();
            SyncListSelection();
        }
    }

    /// <summary>Dynamic texts (counter, empty state, accessible names); English until the host passes the localized ones.</summary>
    public IAppTexts Texts
    {
        get => _texts;
        set
        {
            _texts = value ?? EnglishAppTexts.Instance;
            Bindings?.Update();
            if (_viewModel is null) return;
            foreach (var item in _viewModel.Rows)
            {
                if (RowViewFor(item) is { } row) row.Texts = _texts;
            }
        }
    }

    /// <summary>"Add currency" button (anchor for the currency picker flyout shown by the host).</summary>
    public FrameworkElement AddAnchor => AddCurrencyButton;

    /// <summary>Focuses the selected row (scrolled into view). False when there is no selected row or it can't take the focus.</summary>
    public bool FocusSelectedRow(FocusState state = FocusState.Programmatic)
    {
        if (_viewModel?.SelectedRow is not { } selected) return false;
        FavoritesList.ScrollIntoView(selected);
        var container = FavoritesList.ContainerFromItem(selected) as ListViewItem;
        if (container is null)
        {
            FavoritesList.UpdateLayout();
            container = FavoritesList.ContainerFromItem(selected) as ListViewItem;
        }
        return container is not null && container.Focus(state);
    }

    // ---------- x:Bind helpers ----------

    internal string CountText(int count) => _texts.FavoritesCount(count);

    internal string CountName(int count) => _texts.FavoritesCountAccessible(count);

    internal string AddHelpText(bool canAdd) =>
        canAdd ? string.Empty : _texts.FavoritesLimitReached(AppPreferences.MaxFavorites);

    internal static Visibility ListVisibility(int count) => count > 0 ? Visibility.Visible : Visibility.Collapsed;

    internal static Visibility EmptyVisibility(int count) => count > 0 ? Visibility.Collapsed : Visibility.Visible;

    // ---------- Header ----------

    private void OnAddClick(object sender, RoutedEventArgs e) => AddRequested?.Invoke(this, EventArgs.Empty);

    // ---------- List ----------

    private void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (args.InRecycleQueue) return;
        if (args.ItemContainer is ListViewItem container && container.ContentTemplateRoot is FavoriteRow row)
        {
            row.Texts = _texts;
            row.AttachContainer(container);
        }
    }

    private void OnListSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingSelection || _viewModel is null) return;
        if (FavoritesList.SelectedItem is FavoriteRowViewModel row)
        {
            if (!row.IsSelected) _viewModel.Select(row);
            SyncListSelection();
        }
        else if (_viewModel.SelectedRow is not null)
        {
            // Selection dropped by a collection change (Rows.Move removes then inserts): put it back.
            DispatcherQueue?.TryEnqueue(SyncListSelection);
        }
    }

    private void SyncListSelection()
    {
        _syncingSelection = true;
        try
        {
            object? target = _viewModel?.SelectedRow;
            if (!ReferenceEquals(FavoritesList.SelectedItem, target)) FavoritesList.SelectedItem = target;
        }
        finally
        {
            _syncingSelection = false;
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(FavoritesViewModel.SelectedRow)) SyncListSelection();
    }

    private void OnRowsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        DispatcherQueue?.TryEnqueue(SyncListSelection);
        if (e.Action is NotifyCollectionChangedAction.Remove or NotifyCollectionChangedAction.Move)
            DispatcherQueue?.TryEnqueue(RestoreFocusIfLost);
    }

    /// <summary>The focused row was removed or moved: the focus goes to the selected row instead of nowhere.</summary>
    private void RestoreFocusIfLost()
    {
        if (XamlRoot is null) return;
        var focused = FocusManager.GetFocusedElement(XamlRoot);
        if (focused is null || ReferenceEquals(focused, FavoritesList)) FocusSelectedRow(FocusState.Keyboard);
    }

    private void OnEditEnded(object? sender, FavoriteRowViewModel row)
    {
        // Deferred: when the edit ends because another row was clicked, the selection changes right after.
        DispatcherQueue?.TryEnqueue(() => RowViewFor(row)?.RestoreFocusAfterEdit(row.IsSelected));
    }

    private FavoriteRow? RowViewFor(FavoriteRowViewModel row) =>
        (FavoritesList.ContainerFromItem(row) as ListViewItem)?.ContentTemplateRoot as FavoriteRow;

    // ---------- Keyboard ----------

    private void OnListPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (_viewModel is not { } vm) return;
        bool ctrl = IsKeyDown(VirtualKey.Control);

        if (e.OriginalSource is TextBox box)
        {
            // Edit field of a row (Enter / Escape are handled by the row).
            if (ctrl && e.Key == VirtualKey.C) e.Handled = vm.CopyShortcut(box.SelectedText);
            else if (e.Key is VirtualKey.Up or VirtualKey.Down) e.Handled = true;
            return;
        }

        if (!IsListOrItem(e.OriginalSource)) return; // copy button, etc.: native behavior
        switch (e.Key)
        {
            case VirtualKey.Up when !ctrl:
                vm.SelectPreviousCommand.Execute(null);
                FocusSelectedRow(FocusState.Keyboard);
                e.Handled = true;
                break;
            case VirtualKey.Down when !ctrl:
                vm.SelectNextCommand.Execute(null);
                FocusSelectedRow(FocusState.Keyboard);
                e.Handled = true;
                break;
            case VirtualKey.F2:
            case VirtualKey.Enter:
                e.Handled = vm.EditSelected();
                break;
            case VirtualKey.Delete:
                if (vm.RemoveSelected())
                {
                    e.Handled = true;
                    DispatcherQueue?.TryEnqueue(() => FocusSelectedRow(FocusState.Keyboard));
                }
                break;
            case VirtualKey.C when ctrl:
                e.Handled = vm.CopyShortcut();
                break;
        }
    }

    private void OnListCharacterReceived(UIElement sender, CharacterReceivedRoutedEventArgs e)
    {
        if (e.Handled || _viewModel is not { IsEditing: false } vm || !IsListOrItem(e.OriginalSource)) return;
        if (!char.IsAsciiDigit(e.Character) || IsKeyDown(VirtualKey.Control) || IsKeyDown(VirtualKey.Menu)) return;
        e.Handled = vm.EditSelected(e.Character.ToString());
    }

    private bool IsListOrItem(object? source) => source is ListViewItem || ReferenceEquals(source, FavoritesList);

    private static bool IsKeyDown(VirtualKey key) =>
        InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);
}
