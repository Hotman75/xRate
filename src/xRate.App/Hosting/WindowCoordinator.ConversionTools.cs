using System;
using System.Diagnostics;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Clipboard;
using xRate.Presentation.Conversions;
using xRate.Presentation.Quick;
using xRate.Presentation.ViewModels;

namespace xRate.App.Hosting;

/// <summary>
/// Conversion tools part of the coordinator: conversion history recorder, clipboard shortcut (id 2), "Quick convert" popup of
/// the tray icon and the main screen tools (history, fees, custom rates, backup). Each step is optional: a failure is
/// logged and the converter keeps working without the feature. Released by <c>ExitCoreAsync</c>.
/// </summary>
public sealed partial class WindowCoordinator
{
    private ConversionEngine? _engine;
    private ClipboardConversionController? _clipboardConversion;

    /// <summary>
    /// Recorder of the stable conversions (board, clipboard, quick convert) and shared conversion engine; with the
    /// native shell, the clipboard shortcut linked to the compact window shortcut. Before the settings ViewModel.
    /// </summary>
    private void StartConversionServices()
    {
        try
        {
            _recorder = ConversionToolsFactory.CreateRecorder(_host);
            _engine = ConversionToolsFactory.CreateEngine(_host);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"WindowCoordinator: conversion services unavailable: {ex.Message}");
            return;
        }

        if (_native is null) return;
        try
        {
            // Also used by the Jump List task "Convert clipboard" (WindowCoordinator.Commands.cs).
            _clipboardConversion = ConversionToolsFactory.CreateClipboardConversion(
                _host, _native.ClipboardReader, _native.ConversionNotifier, _engine, _recorder);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"WindowCoordinator: clipboard conversion unavailable: {ex.Message}");
            _clipboardConversion = null;
            return;
        }

        if (_hotkeys is null) return;
        try
        {
            _clipboardShortcut = ClipboardShortcutHost.Create(_host, _native, _hotkeys, _clipboardConversion);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"WindowCoordinator: clipboard shortcut unavailable: {ex.Message}");
            _clipboardShortcut = null;
        }
    }

    /// <summary>History, fees, custom rates and backup on the main screen (copies through its "Copied" toast).</summary>
    private void AttachConversionTools()
    {
        if (_main is null) return;
        try
        {
            _tools = ConversionToolsFactory.CreateTools(_host, _main.ViewModel.CopyFeedback, _main.FileDialogs);
            _main.Screen.AttachConversionTools(_tools);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"WindowCoordinator: conversion tools unavailable: {ex.Message}");
        }
    }

    /// <summary>"Quick convert" window of the tray icon; null when it cannot be created (the menu then has no entry).</summary>
    private ITrayPopup? CreateQuickConvert()
    {
        if (_engine is null) return null;
        CopyFeedbackViewModel? copy = null;
        QuickConvertViewModel? viewModel = null;
        try
        {
            copy = ShellViewModelsFactory.CreateCopyFeedback(_host);
            viewModel = ConversionToolsFactory.CreateQuickConvert(_host, _engine, copy, _recorder);
            _quickConvert = new QuickConvertHost(_host, viewModel, copy);
            return _quickConvert.Popup;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"WindowCoordinator: quick convert unavailable: {ex.Message}");
            // Not handed over to a host: released here (the host owns them only once built).
            viewModel?.Dispose();
            copy?.Dispose();
            return null;
        }
    }
}
