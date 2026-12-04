using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using xRate.Core.Currencies;
using xRate.Presentation.Onboarding;
using xRate.Presentation.Windowing;

namespace xRate.App.Views;

/// <summary>
/// Content of the welcome dialog (see <see cref="WelcomeDialog"/>). The ViewModel is set by the host;
/// the currency picker is shown in place when <see cref="OnboardingViewModel.IsPickerOpen"/>.
/// </summary>
public sealed partial class WelcomeView : UserControl
{
    private OnboardingViewModel? _viewModel;

    public WelcomeView()
    {
        InitializeComponent();
    }

    /// <summary>ViewModel bound by compiled x:Bind.</summary>
    public OnboardingViewModel? ViewModel
    {
        get => _viewModel;
        set
        {
            if (ReferenceEquals(_viewModel, value)) return;
            _viewModel = value;
            WelcomePicker.ViewModel = _viewModel?.Picker;
            Bindings?.Update();
        }
    }

    /// <summary>Focus on the "Get started" button (when the dialog opens).</summary>
    public bool FocusPrimary() => WelcomeGetStartedButton.Focus(FocusState.Programmatic);

    /// <summary>Design maximum height of the view (logical pixels, <c>RootGrid.MaxHeight</c> in XAML).</summary>
    public const double DesignMaxHeight = 600;

    /// <summary>
    /// The natural height of the welcome screen may have changed (favorite added or removed, text wrapped differently):
    /// the host reads <see cref="NaturalHeight"/> again. Raised after layout, never by a mere change of the space given
    /// to the view (the scrolled body keeps its natural height), so resizing the window does not raise it.
    /// </summary>
    public event EventHandler? NaturalHeightChanged;

    /// <summary>
    /// Height (logical pixels) the main welcome screen takes without scrolling, capped at <see cref="DesignMaxHeight"/>;
    /// 0 before its first layout or while the picker replaces it.
    /// </summary>
    public double NaturalHeight
    {
        get
        {
            if (MainPanel.Visibility != Visibility.Visible || BodyPanel.ActualHeight <= 0) return 0;
            double height = HeaderPanel.ActualHeight + BodyPanel.ActualHeight + FooterPanel.ActualHeight
                + 2 * MainPanel.RowSpacing;
            return Math.Min(height, DesignMaxHeight);
        }
    }

    /// <summary>
    /// Smallest view height keeping the header and the buttons whole (header + footer + 2 × row spacing, the body
    /// scrolled down to nothing; see <see cref="DialogFitCalculator.MinimumContentHeightFor"/>).
    /// <see cref="DialogFitCalculator.MinimumContentHeight"/> before the first layout or while the picker replaces the
    /// main screen.
    /// </summary>
    public double MinimumContentHeight
    {
        get
        {
            if (MainPanel.Visibility != Visibility.Visible) return DialogFitCalculator.MinimumContentHeight;
            return DialogFitCalculator.MinimumContentHeightFor(
                HeaderPanel.ActualHeight, FooterPanel.ActualHeight, MainPanel.RowSpacing);
        }
    }

    /// <summary>
    /// Caps the view height (dialog taller than the window: the body scrolls, header and buttons stay visible);
    /// never above <see cref="DesignMaxHeight"/>.
    /// </summary>
    public void SetMaxContentHeight(double maxHeight)
    {
        double value = double.IsFinite(maxHeight) && maxHeight > 0 ? Math.Min(maxHeight, DesignMaxHeight) : DesignMaxHeight;
        if (RootGrid.MaxHeight != value) RootGrid.MaxHeight = value;
    }

    internal static string ItemName(string code, string name) => $"{code}, {name}";

    internal static Visibility MainPanelVisibility(bool isPickerOpen) =>
        isPickerOpen ? Visibility.Collapsed : Visibility.Visible;

    internal static Visibility PickerPanelVisibility(bool isPickerOpen) =>
        isPickerOpen ? Visibility.Visible : Visibility.Collapsed;

    private void OnRemoveFavoriteClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: CurrencyInfo currency })
        {
            _viewModel?.RemoveFavoriteCommand.Execute(currency);
        }
    }

    private void OnSectionSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (e.NewSize.Height != e.PreviousSize.Height) NaturalHeightChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnPickerCloseRequested(object? sender, EventArgs e) => _viewModel?.ClosePickerCommand.Execute(null);
}
