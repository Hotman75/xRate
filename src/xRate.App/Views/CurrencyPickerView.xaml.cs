using System;
using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using xRate.Core.Currencies;
using xRate.Presentation.ViewModels;

namespace xRate.App.Views;

/// <summary>
/// Currency picker: search box (focused on opening), All / Fiat / Metals / Crypto filters, virtualized results.
/// Enter in the search box or a click / Enter on a result chooses (<see cref="CurrencyPickerViewModel.CurrencyChosen"/>);
/// Escape raises <see cref="CloseRequested"/>. Hosted in a Flyout by MainView, which resets the picker
/// (<c>ResetAndExclude</c>) before showing it and calls <see cref="FocusSearch"/> when the flyout opens.
/// </summary>
public sealed partial class CurrencyPickerView : UserControl
{
    private CurrencyPickerViewModel? _viewModel;
    private bool _syncingFilter;

    public CurrencyPickerView()
    {
        InitializeComponent();
        PreviewKeyDown += OnPreviewKeyDown;
    }

    /// <summary>Raised on Escape: the host closes the flyout.</summary>
    public event EventHandler? CloseRequested;

    /// <summary>ViewModel bound with compiled x:Bind.</summary>
    public CurrencyPickerViewModel? ViewModel
    {
        get => _viewModel;
        set
        {
            if (ReferenceEquals(_viewModel, value)) return;
            if (_viewModel is not null) _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _viewModel = value;
            if (_viewModel is not null) _viewModel.PropertyChanged += OnViewModelPropertyChanged;
            Bindings?.Update();
            SyncFilterButtons();
        }
    }

    /// <summary>Focuses the search box and selects its text (call when the flyout opens).</summary>
    public bool FocusSearch()
    {
        bool focused = CurrencyPickerSearchBox.Focus(FocusState.Programmatic);
        CurrencyPickerSearchBox.SelectAll();
        return focused;
    }

    internal static string ItemName(string code, string name) => $"{code}, {name}";

    internal static Visibility NoResultsVisibility(bool hasResults) =>
        hasResults ? Visibility.Collapsed : Visibility.Visible;

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        SyncFilterButtons();
        // Layout of a flyout content is not ready yet at Loaded: focus on the next dispatcher turn.
        DispatcherQueue.TryEnqueue(() => FocusSearch());
    }

    private void OnSearchKeyDown(object sender, KeyRoutedEventArgs e)
    {
        switch (e.Key)
        {
            case VirtualKey.Enter:
                _viewModel?.ChooseFirstCommand.Execute(null);
                e.Handled = true;
                break;
            case VirtualKey.Down:
                FocusFirstResult();
                e.Handled = true;
                break;
        }
    }

    private void OnPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Escape) return;
        CloseRequested?.Invoke(this, EventArgs.Empty);
        e.Handled = true;
    }

    private void OnItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is CurrencyInfo currency) _viewModel?.ChooseCommand.Execute(currency);
    }

    private void OnFilterChecked(object sender, RoutedEventArgs e)
    {
        if (_syncingFilter || _viewModel is null) return;
        _viewModel.KindFilter = KindOf(sender);
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName == nameof(CurrencyPickerViewModel.KindFilter))
            SyncFilterButtons();
    }

    private CurrencyKind? KindOf(object button) =>
        ReferenceEquals(button, FilterFiatButton) ? CurrencyKind.Fiat
        : ReferenceEquals(button, FilterMetalsButton) ? CurrencyKind.Metal
        : ReferenceEquals(button, FilterCryptoButton) ? CurrencyKind.Crypto
        : null;

    private void SyncFilterButtons()
    {
        _syncingFilter = true;
        try
        {
            var kind = _viewModel?.KindFilter;
            FilterAllButton.IsChecked = kind is null;
            FilterFiatButton.IsChecked = kind == CurrencyKind.Fiat;
            FilterMetalsButton.IsChecked = kind == CurrencyKind.Metal;
            FilterCryptoButton.IsChecked = kind == CurrencyKind.Crypto;
        }
        finally
        {
            _syncingFilter = false;
        }
    }

    private void FocusFirstResult()
    {
        if (CurrencyPickerResults.Items.Count == 0) return;
        if (CurrencyPickerResults.ContainerFromIndex(0) is Control item) item.Focus(FocusState.Keyboard);
        else CurrencyPickerResults.Focus(FocusState.Keyboard);
    }
}
