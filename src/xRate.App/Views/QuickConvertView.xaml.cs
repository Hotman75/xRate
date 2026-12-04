using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using xRate.Presentation.Quick;

namespace xRate.App.Views;

/// <summary>
/// Content of the « Quick convert » window (phase 7b §2.4, T22). The owner sets <see cref="ViewModel"/>, puts the view in
/// <c>QuickConvertWindow.PopupContent</c>, calls <see cref="QuickConvertViewModel.Reset"/> then <see cref="FocusInput"/>
/// on <c>Opened</c>, and hides the window on <see cref="QuickConvertViewModel.CloseRequested"/>. Fixed height (one
/// result line, one details or error line) so the window measured when shown does not need to grow.
/// </summary>
public sealed partial class QuickConvertView : UserControl
{
    private QuickConvertViewModel? _viewModel;

    public QuickConvertView()
    {
        InitializeComponent();
    }

    /// <summary>ViewModel bound with compiled x:Bind.</summary>
    public QuickConvertViewModel? ViewModel
    {
        get => _viewModel;
        set
        {
            if (ReferenceEquals(_viewModel, value)) return;
            _viewModel = value;
            Bindings?.Update();
        }
    }

    /// <summary>Focus in the field, text selected (window just shown).</summary>
    public void FocusInput()
    {
        QueryBox.Focus(FocusState.Programmatic);
        QueryBox.SelectAll();
    }

    private void OnQueryKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter || _viewModel is null) return;
        e.Handled = true;
        if (_viewModel.SubmitCommand.CanExecute(null)) _viewModel.SubmitCommand.Execute(null);
    }

    // ---------- x:Bind functions (one per use) ----------

    /// <summary>Copy glyph, check mark while « Copied » is shown.</summary>
    internal static string CopyGlyph(bool copied) => copied ? "" : "";

    internal static string ResultOf(bool hasResult, string? result) => hasResult ? result ?? string.Empty : string.Empty;

    internal static string DetailsOf(bool hasError, string? details) => hasError ? string.Empty : details ?? string.Empty;

    /// <summary>Full details when trimmed; no tooltip when empty.</summary>
    internal static string? DetailsTip(bool hasError, string? details) =>
        hasError || string.IsNullOrEmpty(details) ? null : details;

    internal static Visibility DetailsVisibility(bool hasError) => hasError ? Visibility.Collapsed : Visibility.Visible;

    internal static Visibility ErrorVisibility(bool hasError) => hasError ? Visibility.Visible : Visibility.Collapsed;
}
