using System;
using xRate.Core.Currencies;
using xRate.Presentation.ViewModels;

namespace xRate.App.Hosting;

/// <summary>
/// Phase 7b ViewModels of the main screen tools, built by <see cref="ConversionToolsFactory.CreateTools"/> and
/// handed to <c>MainView.AttachConversionTools</c>: conversion history (footer "History" flyout), fees (settings
/// section and fee pill flyout), settings backup, custom rate editor of a pair. Owned by the window coordinator,
/// disposed at exit.
/// </summary>
public sealed class ConversionTools : IDisposable
{
    private readonly Func<CurrencyCode, CurrencyCode, CustomRateViewModel> _createCustomRate;
    private bool _disposed;

    public ConversionTools(
        ConversionHistoryViewModel history,
        FeesViewModel fees,
        BackupViewModel backup,
        Func<CurrencyCode, CurrencyCode, CustomRateViewModel> createCustomRate)
    {
        History = history ?? throw new ArgumentNullException(nameof(history));
        Fees = fees ?? throw new ArgumentNullException(nameof(fees));
        Backup = backup ?? throw new ArgumentNullException(nameof(backup));
        _createCustomRate = createCustomRate ?? throw new ArgumentNullException(nameof(createCustomRate));
    }

    /// <summary>Conversion history panel.</summary>
    public ConversionHistoryViewModel History { get; }

    /// <summary>Fees (settings section, flyout of the fee pill).</summary>
    public FeesViewModel Fees { get; }

    /// <summary>Settings export / import.</summary>
    public BackupViewModel Backup { get; }

    /// <summary>Custom rate editor of <paramref name="base"/> → <paramref name="quote"/> (one per opening).</summary>
    public CustomRateViewModel CreateCustomRate(CurrencyCode @base, CurrencyCode quote) => _createCustomRate(@base, quote);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        History.Dispose();
        Fees.Dispose();
    }
}
