using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using xRate.Core.Currencies;
using xRate.Presentation.ViewModels;

namespace xRate.App.Views;

/// <summary>
/// Content of the compact window (T13, 300×140): title bar with the drag area (<see cref="DragRegion"/>) and the Pin,
/// Expand and Close buttons, main line (editable source amount, target amount — click copies), secondary line
/// (other favorites, shortcut reminder from <see cref="HotkeyText"/>), input error and empty state.
/// Set <see cref="ViewModel"/> after creation. Code-behind: input → <see cref="CompactViewModel.UpdateText"/>,
/// focus, Escape → <see cref="CompactViewModel.CloseCommand"/>, key caps.
/// </summary>
public sealed partial class CompactView : UserControl
{
    private CompactViewModel? _viewModel;
    private string _hotkeyText = string.Empty;

    public CompactView()
    {
        InitializeComponent();
        BuildKeyCaps();
    }

    /// <summary>Compact ViewModel, bound with compiled x:Bind.</summary>
    public CompactViewModel? ViewModel
    {
        get => _viewModel;
        set
        {
            if (ReferenceEquals(_viewModel, value)) return;
            _viewModel = value;
            Bindings?.Update();
        }
    }

    /// <summary>
    /// Shortcut shown as key caps on the secondary line ("Ctrl + Alt + X", as SettingsViewModel.HotkeyText);
    /// empty hides the reminder (shortcut off, demo).
    /// </summary>
    public string HotkeyText
    {
        get => _hotkeyText;
        set
        {
            value ??= string.Empty;
            if (string.Equals(_hotkeyText, value, StringComparison.Ordinal)) return;
            _hotkeyText = value;
            BuildKeyCaps();
        }
    }

    /// <summary>Title bar minus its buttons: the window drag area (CompactWindowChrome).</summary>
    public FrameworkElement DragRegion => DragArea;

    /// <summary>Gives the keyboard focus to the amount input and selects its text.</summary>
    public bool FocusAmount()
    {
        bool focused = AmountBox.Focus(FocusState.Programmatic);
        if (focused) AmountBox.SelectAll();
        return focused;
    }

    // ---------- Gestures ----------

    private void OnAmountTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_viewModel is not { } vm) return;
        // Text pushed by the ViewModel (new source, main window input): not a user input.
        if (string.Equals(AmountBox.Text, vm.Text, StringComparison.Ordinal)) return;
        vm.UpdateText(AmountBox.Text);
    }

    /// <summary>Escape hides the window (the bar buttons are not tab stops, see VisualProto test 4).</summary>
    private void OnRootKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Escape || _viewModel is null) return;
        if (_viewModel.CloseCommand.CanExecute(null)) _viewModel.CloseCommand.Execute(null);
        e.Handled = true;
    }

    // ---------- Key caps ----------

    private void BuildKeyCaps()
    {
        KeyCaps.Children.Clear();
        if (_hotkeyText.Length == 0)
        {
            KeyCaps.Margin = default;
            return;
        }

        KeyCaps.Margin = new Thickness(8, 0, 0, 0);
        var style = (Style)Resources["CompactKeyCapBorderStyle"];
        var textStyle = Application.Current.Resources.TryGetValue("KeyCapTextStyle", out var s) ? s as Style : null;
        foreach (string key in _hotkeyText.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var text = new TextBlock
            {
                Style = textStyle,
                Text = key,
                FontSize = 10.5,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            KeyCaps.Children.Add(new Border { Style = style, Child = text });
        }
    }

    // ---------- x:Bind functions ----------

    internal static string CodeText(CurrencyCode code) => code.Value ?? string.Empty;

    // Pitfall: the XAML compiler generates broken fallback code when the same function, with the same arguments,
    // is bound twice in one view → one function per use (RowCode/TargetFlagCode, RowsVisibility/KeyCapsVisibility).
    internal static string RowCode(CompactRowViewModel? row) => row is null ? string.Empty : CodeText(row.Code);

    internal static string TargetFlagCode(CompactRowViewModel? row) => RowCode(row);

    /// <summary>Accessible name of a value: "83,50 GBP" (data only, nothing to translate).</summary>
    internal static string RowName(string? amountText, CurrencyCode code) =>
        string.IsNullOrEmpty(amountText) ? CodeText(code) : $"{amountText} {CodeText(code)}";

    internal static string TargetName(string? amountText, CompactRowViewModel? target) =>
        target is null ? string.Empty : RowName(amountText, target.Code);

    internal static Visibility CollapsedIf(bool value) => value ? Visibility.Collapsed : Visibility.Visible;

    /// <summary>Other favorites and key caps: shown with favorites and without input error.</summary>
    internal static Visibility RowsVisibility(bool isEmpty, bool hasError) =>
        !isEmpty && !hasError ? Visibility.Visible : Visibility.Collapsed;

    internal static Visibility KeyCapsVisibility(bool isEmpty, bool hasError) => RowsVisibility(isEmpty, hasError);

    /// <summary>Empty state: no favorite, and no input error (the error wins).</summary>
    internal static Visibility EmptyVisibility(bool isEmpty, bool hasError) =>
        isEmpty && !hasError ? Visibility.Visible : Visibility.Collapsed;
}
