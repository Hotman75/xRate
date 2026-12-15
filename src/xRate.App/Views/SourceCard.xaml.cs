using System;
using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.Foundation;
using xRate.Core.Currencies;
using xRate.Presentation.ViewModels;

namespace xRate.App.Views;

/// <summary>
/// Source card: flag, code and name (opens the currency picker through
/// <see cref="CurrencyPickRequested"/>), "…" menu (copies, default pair), Swap, 40 px amount input,
/// symbol, input error, greyed amount + "from USD" while a row drives the amount.
/// Set <see cref="ViewModel"/> (and optionally <see cref="DefaultPair"/>) after creation.
/// Code-behind: input → <see cref="SourceCardViewModel.UpdateText"/>, focus, driver visual state, layout of the amount.
/// </summary>
public sealed partial class SourceCard : UserControl
{
    private SourceCardViewModel? _viewModel;
    private DefaultPairViewModel? _defaultPair;
    private SourceCardViewModel? _observed;

    public SourceCard()
    {
        InitializeComponent();
        InitializeCaretBehavior();
        InitializeClear();
        InitializeComputed();
        // Hidden hint: no SizeChanged, the room of the amount is recomputed here.
        DriverHint.RegisterPropertyChangedCallback(VisibilityProperty, (_, _) => UpdateAmountMaxWidth());
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    /// <summary>
    /// Raised when the currency button is clicked; the argument is the button (anchor for the picker flyout).
    /// The host opens the currency picker in "change source" mode.
    /// </summary>
    public event TypedEventHandler<SourceCard, FrameworkElement>? CurrencyPickRequested;

    /// <summary>Source card ViewModel, bound with compiled x:Bind.</summary>
    public SourceCardViewModel? ViewModel
    {
        get => _viewModel;
        set
        {
            if (ReferenceEquals(_viewModel, value)) return;
            _viewModel = value;
            Bindings?.Update();
            if (IsLoaded) Observe(value);
        }
    }

    /// <summary>Default pair (Set / Reset in the "…" menu); null hides both items.</summary>
    public DefaultPairViewModel? DefaultPair
    {
        get => _defaultPair;
        set
        {
            if (ReferenceEquals(_defaultPair, value)) return;
            _defaultPair = value;
            Bindings?.Update();
        }
    }

    /// <summary>Currency button (anchor for a flyout shown by the host).</summary>
    public FrameworkElement CurrencyAnchor => CurrencyButton;

    /// <summary>Gives the keyboard focus to the amount input and selects its text.</summary>
    public bool FocusAmount()
    {
        bool focused = AmountBox.Focus(FocusState.Programmatic);
        if (focused) AmountBox.SelectAll();
        return focused;
    }

    // ---------- Lifetime ----------

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        Observe(_viewModel);
        UpdateAmountMaxWidth();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e) => Observe(null);

    /// <summary>Follows IsDrivenByRow of <paramref name="viewModel"/> (visual state); null stops.</summary>
    private void Observe(SourceCardViewModel? viewModel)
    {
        if (!ReferenceEquals(_observed, viewModel))
        {
            if (_observed is not null) _observed.PropertyChanged -= OnViewModelPropertyChanged;
            _observed = viewModel;
            if (_observed is not null) _observed.PropertyChanged += OnViewModelPropertyChanged;
        }
        UpdateDriverState();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SourceCardViewModel.IsDrivenByRow) or null or "") UpdateDriverState();
    }

    private void UpdateDriverState() =>
        VisualStateManager.GoToState(this, _observed?.IsDrivenByRow == true ? "RowDriving" : "SourceDriving", useTransitions: false);

    // ---------- Gestures ----------

    private void OnCurrencyClick(object sender, RoutedEventArgs e) => CurrencyPickRequested?.Invoke(this, CurrencyButton);

    private void OnAmountTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_viewModel is not { } vm) return;
        // Text pushed by the ViewModel (row driving, swap, new source): not a user input.
        if (string.Equals(AmountBox.Text, vm.Text, StringComparison.Ordinal)) return;
        vm.UpdateText(AmountBox.Text);
    }

    private void OnAmountAreaTapped(object sender, TappedRoutedEventArgs e)
    {
        AmountBox.Focus(FocusState.Pointer);
        e.Handled = true;
    }

    // ---------- Layout ----------

    private void OnAmountLayoutChanged(object sender, SizeChangedEventArgs e) => UpdateAmountMaxWidth();

    /// <summary>
    /// The amount sits in an Auto column (so "from USD" follows it, as in the design): its width is capped to the room
    /// left by the hint, the ✕ and the symbol, so a long amount scrolls inside the input instead of being cut.
    /// </summary>
    private void UpdateAmountMaxWidth()
    {
        double room = AmountRow.ActualWidth - AmountRow.Padding.Left - AmountRow.Padding.Right - ClearColumn.Width.Value;
        if (DriverHint.Visibility == Visibility.Visible) room -= DriverHint.ActualWidth + DriverHint.Margin.Left;
        if (SymbolText.ActualWidth > 0) room -= SymbolText.ActualWidth + SymbolText.Margin.Left;
        AmountBox.MaxWidth = Math.Max(AmountBox.MinWidth, room);
    }

    // ---------- x:Bind functions ----------

    internal static string CodeText(CurrencyInfo? currency) => currency?.Code.Value ?? string.Empty;

    internal static string NameText(CurrencyInfo? currency) =>
        currency is null || string.Equals(currency.Name, currency.Code.Value, StringComparison.Ordinal)
            ? string.Empty
            : currency.Name;

    /// <summary>Accessible name of the currency button: "EUR Euro" (data only, nothing to translate).</summary>
    internal static string CurrencyName(CurrencyInfo? currency)
    {
        if (currency is null) return string.Empty;
        string name = NameText(currency);
        return name.Length == 0 ? currency.Code.Value : $"{currency.Code.Value} {name}";
    }

    internal static string SymbolOf(CurrencyInfo? currency) => currency?.Symbol ?? string.Empty;

    internal static Visibility VisibleIfNotNull(object? value) => value is null ? Visibility.Collapsed : Visibility.Visible;
}
