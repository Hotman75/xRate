using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using xRate.Core.Helpers;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Board;
using xRate.Presentation.Conversions;
using xRate.Presentation.Palette;
using xRate.Presentation.Text;

namespace xRate.App.Views;

/// <summary>
/// Rate context bar (phase 7b §2, T19): « Fee 2.5% » and « Rates of Mar 1, 2024 » pills, dated rates loading,
/// effective date and dated error. Hidden while <see cref="Context"/> is null or not <see cref="BoardRateContext.IsVisible"/>.
/// Integration: bind <see cref="Context"/> to BoardState.Context, set <see cref="Texts"/>, and either give
/// <see cref="FeeFlyout"/> / <see cref="DateFlyout"/> (shown at the pill on click) or handle the *EditRequested events;
/// the « × » buttons raise <see cref="FeeRemoveRequested"/> / <see cref="DateRemoveRequested"/>.
/// </summary>
public sealed partial class RateContextBar : UserControl
{
    /// <summary>Identifies the <see cref="Context"/> dependency property.</summary>
    public static readonly DependencyProperty ContextProperty = DependencyProperty.Register(
        nameof(Context), typeof(BoardRateContext), typeof(RateContextBar),
        new PropertyMetadata(null, (d, _) => ((RateContextBar)d).UpdateVisibility()));

    private IAppTexts _texts = EnglishAppTexts.Instance;

    public RateContextBar()
    {
        InitializeComponent();
    }

    /// <summary>Raised when the fee pill is clicked (after <see cref="FeeFlyout"/> is shown, if any).</summary>
    public event EventHandler? FeeEditRequested;

    /// <summary>Raised by the « × » of the fee pill.</summary>
    public event EventHandler? FeeRemoveRequested;

    /// <summary>Raised when the date pill is clicked (after <see cref="DateFlyout"/> is shown, if any).</summary>
    public event EventHandler? DateEditRequested;

    /// <summary>Raised by the « × » of the date pill.</summary>
    public event EventHandler? DateRemoveRequested;

    /// <summary>Rate context of the board (BoardState.Context); null hides the bar.</summary>
    public BoardRateContext? Context
    {
        get => (BoardRateContext?)GetValue(ContextProperty);
        set => SetValue(ContextProperty, value);
    }

    /// <summary>Interface texts; English by default and when set to null.</summary>
    public IAppTexts Texts
    {
        get => _texts;
        set
        {
            var texts = value ?? EnglishAppTexts.Instance;
            if (ReferenceEquals(_texts, texts)) return;
            _texts = texts;
            Bindings?.Update();
        }
    }

    /// <summary>Fee editor shown under the fee pill on click (for example a Flyout holding a <see cref="FeesSection"/>).</summary>
    public FlyoutBase? FeeFlyout { get; set; }

    /// <summary>Past date editor shown under the date pill on click (for example a Flyout holding an <see cref="AsOfDateFlyout"/>).</summary>
    public FlyoutBase? DateFlyout { get; set; }

    /// <summary>Element under which a fee editor opens.</summary>
    public FrameworkElement FeeAnchor => FeePill;

    /// <summary>Element under which a date editor opens.</summary>
    public FrameworkElement DateAnchor => DatePill;

    private void UpdateVisibility() =>
        Visibility = Context is { IsVisible: true } ? Visibility.Visible : Visibility.Collapsed;

    // ---------- Events ----------

    private void OnFeeClick(object sender, RoutedEventArgs e)
    {
        FeeFlyout?.ShowAt(FeePill);
        FeeEditRequested?.Invoke(this, EventArgs.Empty);
    }

    private void OnFeeRemoveClick(object sender, RoutedEventArgs e) => FeeRemoveRequested?.Invoke(this, EventArgs.Empty);

    private void OnDateClick(object sender, RoutedEventArgs e)
    {
        DateFlyout?.ShowAt(DatePill);
        DateEditRequested?.Invoke(this, EventArgs.Empty);
    }

    private void OnDateRemoveClick(object sender, RoutedEventArgs e) => DateRemoveRequested?.Invoke(this, EventArgs.Empty);

    // ---------- Formatting ----------

    private static string Pill(IAppTexts? texts, double? fee) =>
        texts is null || fee is not { } f ? string.Empty : texts.FeePill(PaletteAdjustments.FormatPercent(f, UserCulture.Current));

    private static string Dated(IAppTexts? texts, DateOnly? date) =>
        texts is null || date is not { } d ? string.Empty : texts.RatesOf(ConversionDateFormatter.LongDate(d, UserCulture.Current));

    private static string RemoveOf(IAppTexts? texts, string pill) =>
        texts is null || pill.Length == 0 ? string.Empty : $"{texts.Remove} {pill}";

    private static Visibility VisibleIf(bool value) => value ? Visibility.Visible : Visibility.Collapsed;

    // ---------- x:Bind functions (one per use: nullable path) ----------

    internal static Visibility FeeVisibility(BoardRateContext? context) => VisibleIf(context?.FeePercent is not null);

    internal static string FeeText(IAppTexts? texts, BoardRateContext? context) => Pill(texts, context?.FeePercent);

    internal static string FeeName(IAppTexts? texts, BoardRateContext? context) => Pill(texts, context?.FeePercent);

    internal static string FeeRemoveName(IAppTexts? texts, BoardRateContext? context) =>
        RemoveOf(texts, Pill(texts, context?.FeePercent));

    internal static string FeeRemoveTip(IAppTexts? texts) => texts?.Remove ?? string.Empty;

    internal static Visibility DateVisibility(BoardRateContext? context) => VisibleIf(context?.AsOf is not null);

    internal static string DateText(IAppTexts? texts, BoardRateContext? context) => Dated(texts, context?.AsOf);

    internal static string DateName(IAppTexts? texts, BoardRateContext? context) => Dated(texts, context?.AsOf);

    internal static string DateRemoveName(IAppTexts? texts, BoardRateContext? context) =>
        RemoveOf(texts, Dated(texts, context?.AsOf));

    internal static string DateRemoveTip(IAppTexts? texts) => texts?.Remove ?? string.Empty;

    internal static bool IsLoading(BoardRateContext? context) => context?.IsLoadingDated == true;

    internal static string EffectiveText(IAppTexts? texts, BoardRateContext? context) =>
        texts is null || context?.EffectiveDate is not { } d
            ? string.Empty
            : texts.RateOf(ConversionDateFormatter.LongDate(d, UserCulture.Current));

    internal static Visibility EffectiveVisibility(BoardRateContext? context) =>
        VisibleIf(context is { EffectiveDate: not null, IsLoadingDated: false, DatedError: null });

    internal static string ErrorText(BoardRateContext? context) => context?.DatedError ?? string.Empty;

    internal static Visibility ErrorVisibility(BoardRateContext? context) =>
        VisibleIf(!string.IsNullOrEmpty(context?.DatedError));
}
