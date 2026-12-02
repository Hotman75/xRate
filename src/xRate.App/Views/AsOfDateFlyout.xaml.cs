using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using xRate.App.Controls;
using xRate.Core.Parsing;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Text;

namespace xRate.App.Views;

/// <summary>
/// Past date editor (phase 7b §2, T19), content of a Flyout opened by « Convert at a past date… » (source card menu)
/// or the « Rates of … » pill of <see cref="RateContextBar"/>. Dates from <see cref="QueryDateParser.MinDate"/>
/// (Jan 4, 1999) to today. The owner sets <see cref="SelectedDate"/> (BoardState.Context.AsOf) before showing it,
/// calls <see cref="FocusPicker"/> on Opened and handles <see cref="DateApplied"/> (IBoardController.SetAsOf, then
/// hides the Flyout). Today is reported as null (current rates).
/// </summary>
public sealed partial class AsOfDateFlyout : UserControl
{
    private IAppTexts _texts = EnglishAppTexts.Instance;
    private DateOnly? _selectedDate;
    private bool _syncing;

    public AsOfDateFlyout()
    {
        InitializeComponent();
        SyncPicker();
    }

    /// <summary>Raised by « Apply » with the date chosen; null = today (current rates).</summary>
    public event EventHandler<DateOnly?>? DateApplied;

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

    /// <summary>Date shown by the picker; null = today. Set it before showing the Flyout.</summary>
    public DateOnly? SelectedDate
    {
        get => _selectedDate;
        set
        {
            _selectedDate = value;
            SyncPicker();
        }
    }

    /// <summary>Focus on the date picker (Flyout just opened).</summary>
    public void FocusPicker() => DatePicker.Focus(FocusState.Programmatic);

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    /// <summary>Bounds (today moves on) and date shown.</summary>
    private void SyncPicker()
    {
        _syncing = true;
        try
        {
            DateOnly today = Today;
            DatePicker.MinDate = CalendarDates.ToPicker(QueryDateParser.MinDate);
            DatePicker.MaxDate = CalendarDates.ToPicker(today);
            DateOnly shown = _selectedDate is { } d ? Clamp(d, today) : today;
            DatePicker.Date = CalendarDates.ToPicker(shown);
        }
        finally
        {
            _syncing = false;
        }
    }

    private static DateOnly Clamp(DateOnly date, DateOnly today) =>
        date < QueryDateParser.MinDate ? QueryDateParser.MinDate : date > today ? today : date;

    private void OnDateChanged(CalendarDatePicker sender, CalendarDatePickerDateChangedEventArgs args)
    {
        if (_syncing) return;
        DateOnly? picked = CalendarDates.FromPicker(sender.Date);
        _selectedDate = picked is { } d && d < Today ? d : null;
    }

    private void OnApplyClick(object sender, RoutedEventArgs e)
    {
        DateOnly? picked = CalendarDates.FromPicker(DatePicker.Date);
        DateOnly? date = picked is { } d && d < Today ? Clamp(d, Today) : null;
        _selectedDate = date;
        DateApplied?.Invoke(this, date);
    }

    // ---------- x:Bind functions (one per use) ----------

    /// <summary>« Convert at a past date… » without its ellipsis.</summary>
    internal static string TitleOf(IAppTexts? texts) => WithoutEllipsis(texts?.ConvertAtPastDate);

    internal static string PickerName(IAppTexts? texts) => WithoutEllipsis(texts?.ConvertAtPastDate);

    internal static string ApplyText(IAppTexts? texts) => texts?.ChartApply ?? string.Empty;

    private static string WithoutEllipsis(string? text) => (text ?? string.Empty).TrimEnd('…', '.', ' ');
}
