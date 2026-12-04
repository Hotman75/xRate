using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls.Primitives;
using xRate.App.Hosting;
using xRate.Presentation.Abstractions;
using xRate.Presentation.ViewModels;

namespace xRate.App.Views;

/// <summary>
/// Phase 7b part of the main screen. Rate context bar under the source card (« Fee 2.5% », « Rates of … »): the date
/// pill and « Convert at a past date… » work from <c>Initialize</c> (IBoardController.SetAsOf); the fee pill, the
/// « Fees and custom rates… » entry, the footer « History » flyout, « Set custom rate… » of a favorite and the
/// Fees / Backup settings sections need <see cref="AttachConversionTools"/>.
/// </summary>
public sealed partial class MainView
{
    private ConversionTools? _tools;
    private IAppTexts? _texts;

    /// <summary>
    /// Phase 7b: conversion history, fees, custom rates and settings backup. Call once, after <c>Initialize</c>.
    /// </summary>
    public void AttachConversionTools(ConversionTools tools)
    {
        ArgumentNullException.ThrowIfNull(tools);
        if (_favorites is null) throw new InvalidOperationException("MainView.Initialize must run before AttachConversionTools.");
        if (_tools is not null) throw new InvalidOperationException("MainView conversion tools are already attached.");

        _tools = tools;

        HistoryPanelView.ViewModel = tools.History;
        FooterView.HistoryFlyout = HistoryFlyout;

        FeeEditorView.ViewModel = tools.Fees;
        ContextBarView.FeeFlyout = FeeFlyout;

        SettingsPanelView.Fees = tools.Fees;
        SettingsPanelView.Backup = tools.Backup;

        _favorites.SetCustomRateRequested += OnSetCustomRateRequested;
    }

    /// <summary>
    /// Constructor: the bar collapses / shows itself, the body rows follow and the window height is fitted
    /// (RETOURS-TESTS §7 R1; its later size changes go through OnFixedPartSizeChanged).
    /// </summary>
    private void InitializeRateContext() =>
        ContextBarView.RegisterPropertyChangedCallback(VisibilityProperty, (_, _) =>
        {
            UpdateLayoutRows();
            RequestContentFit();
        });

    /// <summary><c>Initialize</c>: texts of the bar and of the date editor, date flyout of the « Rates of … » pill.</summary>
    private void AttachRateContext(IAppTexts texts)
    {
        _texts = texts;
        ContextBarView.Texts = texts;
        ContextBarView.DateFlyout = DateFlyout;
    }

    /// <summary>The view unloads (window closing): stop following the favorites.</summary>
    private void DetachConversionTools()
    {
        if (_favorites is not null) _favorites.SetCustomRateRequested -= OnSetCustomRateRequested;
    }

    /// <summary>Height taken by the bar in the body (0 while collapsed).</summary>
    private double ContextBarHeight() =>
        ContextBarView.Visibility == Visibility.Visible
            ? ContextBarView.ActualHeight + ContextBarView.Margin.Top + ContextBarView.Margin.Bottom
            : 0;

    // ---------- Source card menu ----------
    // Anchored to the "…" button near the right edge: the editor opens aligned on its right edge, inside the window.

    private void OnSourceFeesRequested(SourceCard sender, FrameworkElement anchor)
    {
        if (_tools is null) return;
        // The menu is still closing: open the editor on the next dispatcher turn.
        DispatcherQueue.TryEnqueue(() => FeeFlyout.ShowAt(anchor, new FlyoutShowOptions { Placement = FlyoutPlacementMode.BottomEdgeAlignedRight }));
    }

    private void OnSourcePastDateRequested(SourceCard sender, FrameworkElement anchor) =>
        DispatcherQueue.TryEnqueue(() => DateFlyout.ShowAt(anchor, new FlyoutShowOptions { Placement = FlyoutPlacementMode.BottomEdgeAlignedRight }));

    // ---------- Fees ----------

    private void OnFeeFlyoutOpened(object? sender, object e) =>
        DispatcherQueue.TryEnqueue(() => FeeEditorView.FocusFee());

    private void OnFeeRemoveRequested(object? sender, EventArgs e)
    {
        var command = _tools?.Fees.ClearCommand;
        if (command is not null && command.CanExecute(null)) command.Execute(null);
    }

    // ---------- Past date ----------

    /// <summary>Before each opening: current date of the board and texts.</summary>
    private void OnDateFlyoutOpening(object? sender, object e)
    {
        if (_texts is not null) DateEditorView.Texts = _texts;
        DateEditorView.SelectedDate = _viewModel?.Source.AsOf;
    }

    private void OnDateFlyoutOpened(object? sender, object e) =>
        DispatcherQueue.TryEnqueue(() => DateEditorView.FocusPicker());

    /// <summary>« Apply »: dated rates (null = today, current rates), then the flyout closes.</summary>
    private void OnDateApplied(object? sender, DateOnly? date)
    {
        _viewModel?.Source.SetAsOf(date);
        DateFlyout.Hide();
    }

    private void OnDateRemoveRequested(object? sender, EventArgs e) => _viewModel?.Source.SetAsOf(null);

    // ---------- History ----------

    private void OnHistoryCloseRequested(object? sender, EventArgs e) => HistoryFlyout.Hide();

    // ---------- Custom rate ----------

    /// <summary>« Set custom rate… » of a row: editor for source → row currency, in a flyout anchored to the row.</summary>
    private void OnSetCustomRateRequested(FavoriteRowViewModel row)
    {
        // The row menu is still closing: open the editor flyout on the next dispatcher turn.
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_tools is null || _viewModel is null) return;
            var editor = _tools.CreateCustomRate(_viewModel.Source.Code, row.Code);
            CustomRatePresenter.Show(FindRowContainer(row) ?? FavoritesView, editor);
        });
    }
}
