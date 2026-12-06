using System;
using System.Threading.Tasks;
using xRate.Core.Currencies;
using xRate.Core.Settings;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Board;
using xRate.Presentation.Clipboard;
using xRate.Presentation.Conversions;
using xRate.Presentation.Palette.Search;
using xRate.Presentation.Quick;
using xRate.Presentation.ViewModels;

namespace xRate.App.Hosting;

/// <summary>
/// Builds the conversion tools ViewModels and services (conversion engine, conversion history, fees, custom rates, backup,
/// clipboard conversion, quick convert) from the process <see cref="AppHost"/>. Manual composition, no reflection.
/// Demo mode: the conversion history lives in memory and the preferences are the in-memory demo ones (nothing written).
/// </summary>
public static class ConversionToolsFactory
{
    /// <summary>
    /// Conversion engine shared by the clipboard shortcut and the quick convert window: rates of the shared cache
    /// (refreshed if stale), dated rates of <c>CoreServices.HistoricalRates</c>, defaults read from the board.
    /// </summary>
    public static ConversionEngine CreateEngine(AppHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        var core = host.Core;
        var board = RequireBoard(host);
        var time = core.Time;
        var acquirer = new PaletteRateAcquirer(
            core.Rates,
            ct => core.Rates.RefreshIfStaleAsync(ct),
            () => time.GetUtcNow().UtcDateTime,
            core.HistoricalRates);
        return new ConversionEngine(acquirer, core.Preferences, () => ConversionDefaults.FromBoard(board.State), time);
    }

    /// <summary>Records the stable conversions of the board (2 s), of the clipboard shortcut and of quick convert.</summary>
    public static ConversionHistoryRecorder CreateRecorder(AppHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        return new ConversionHistoryRecorder(
            RequireBoard(host), host.Core.ConversionHistory, host.Core.Preferences, host.Core.Time, dispatcher: host.Dispatcher);
    }

    /// <summary>Conversion of the clipboard (or of the selection) on the clipboard shortcut, shown in a notification.</summary>
    public static ClipboardConversionController CreateClipboardConversion(
        AppHost host, IClipboardReader reader, IConversionNotifier notifier, ConversionEngine engine, ConversionHistoryRecorder? recorder)
    {
        ArgumentNullException.ThrowIfNull(host);
        return new ClipboardConversionController(reader, notifier, engine, host.Clipboard, host.Core.Preferences, host.Texts, recorder);
    }

    /// <summary>"Quick convert" window ViewModel (its own "Copied" feedback, owned by the caller).</summary>
    public static QuickConvertViewModel CreateQuickConvert(
        AppHost host, ConversionEngine engine, CopyFeedbackViewModel copy, ConversionHistoryRecorder? recorder)
    {
        ArgumentNullException.ThrowIfNull(host);
        return new QuickConvertViewModel(engine, copy, host.Texts, recorder);
    }

    /// <summary>
    /// ViewModels of the main screen tools: conversion history (copies through <paramref name="copy"/>, the main
    /// screen toast), fees, settings backup (dialogs of the main window), custom rate editor factory.
    /// </summary>
    public static ConversionTools CreateTools(AppHost host, CopyFeedbackViewModel copy, IFileDialogs fileDialogs)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(copy);
        ArgumentNullException.ThrowIfNull(fileDialogs);

        var core = host.Core;
        var board = RequireBoard(host);
        var update = Update(host);
        var rates = host.Rates;

        var history = new ConversionHistoryViewModel(core.ConversionHistory, board, copy, host.Texts, host.Dispatcher);
        var fees = new FeesViewModel(core.Preferences, update, host.Dispatcher, host.Texts);
        // "Check your bank's fee": raw market rate from the shared cache, or the board's dated rates / historical cache when a past date is active (no network call).
        fees.BankCheck = new BankMarkupViewModel(
            board,
            (paid, received) =>
                rates.GetCachedRates(paid.Value, [received.Value]).TryGetValue(received.Value, out double rate) ? rate : null,
            fees.ApplyCustomPercent,
            host.Texts,
            historicalRates: core.HistoricalRates);
        var backup = new BackupViewModel(core.Preferences, update, core.Backup, fileDialogs, core.AlertManager, core.IsDemo, host.Texts);

        // Market rate of the pair read from the shared cache (placeholder of the editor, no network call).
        CustomRateViewModel CreateCustomRate(CurrencyCode @base, CurrencyCode quote) =>
            new(core.Preferences, update, host.Texts, @base, quote,
                rates.GetCachedRates(@base.Value, [quote.Value]).TryGetValue(quote.Value, out double rate) ? rate : null);

        return new ConversionTools(history, fees, backup, CreateCustomRate);
    }

    private static IBoardController RequireBoard(AppHost host) =>
        host.Board ?? throw new InvalidOperationException("AppHostOptions.BoardFactory is required for the conversion tools.");

    // Lambda, not a method group: UpdateAsync has an optional CancellationToken.
    private static Func<Action<AppPreferences>, Task> Update(AppHost host)
    {
        var updater = host.PreferencesUpdater;
        return mutate => updater.UpdateAsync(mutate);
    }
}
