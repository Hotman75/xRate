using System;
using xRate.Core.Services;

namespace xRateExt.Search;

/// <summary>
/// Loading state of a page (v1 N12): a fetch of the current search is running, or the shared cache is syncing.
/// Reports changes through the given callback (the page sets <c>IsLoading</c>).
/// </summary>
internal sealed class LoadingIndicator
{
    private readonly CurrencyService _rates;
    private readonly Action<bool> _apply;
    private volatile bool _isFetching;

    public LoadingIndicator(CurrencyService rates, Action<bool> apply)
    {
        _rates = rates;
        _apply = apply;
    }

    /// <summary>Marks the fetch of the current search as running or done, then updates the indicator.</summary>
    public void SetFetching(bool value)
    {
        _isFetching = value;
        Update();
    }

    /// <summary>Re-evaluates the indicator (after a sync state change).</summary>
    public void Update() => _apply(_isFetching || _rates.IsSyncing);
}
