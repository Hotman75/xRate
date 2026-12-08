using System;
using System.Threading.Tasks;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Core.Models;
using xRate.Core.Services;
using xRate.Presentation.Palette;
using xRateExt.Commands;
using xRateExt.Text;

namespace xRateExt.Helpers;

/// <summary>
/// Forces a refresh of the shared rates cache, then asks the page to redraw.
/// Runs in the background so the palette stays responsive.
/// </summary>
/// <remarks>
/// A failed refresh (offline, HTTP error, exception) is reported by a toast; a failure of the redraw is
/// caught (never an unobserved exception on the thread pool). Success stays silent (v1): the page shows the new rates.
/// While it runs, the page shows the indeterminate "Refreshing rates…" status message (<see cref="RefreshStatus"/>).
/// </remarks>
internal sealed partial class RefreshRatesCommand : InvokableCommand
{
    private readonly CurrencyService _currencyService;
    private readonly Action _onRefreshed;
    private readonly Action? _onSucceeded;
    private readonly IPaletteTexts _texts;
    private readonly RefreshStatus _status;

    /// <param name="texts">Texts of the failure toast; null: the extension resources.</param>
    /// <param name="onSucceeded">Runs after a successful refresh only, before the redraw (the page drops
    /// its fetched dated rates and 7-day series so they are fetched again).</param>
    public RefreshRatesCommand(CurrencyService currencyService, Action onRefreshed, IPaletteTexts? texts = null, Action? onSucceeded = null)
    {
        _currencyService = currencyService;
        _onRefreshed = onRefreshed;
        _onSucceeded = onSucceeded;
        _texts = texts ?? ResourcePaletteTexts.Instance;
        _status = new RefreshStatus(_texts.RefreshingRates);

        this.Id = ExtensionIdentity.RefreshRatesCommandId;
        this.Name = Loc.Get("RefreshRates", "Refresh rates");
        this.Icon = new IconInfo("\uE72C");
    }

    public override ICommandResult Invoke() =>
        SafeInvoke.RunInBackground(RefreshAsync, _texts, "Refresh rates");

    /// <summary>
    /// Refresh under the "Refreshing rates…" status message, redraw, then the failure text (null on success).
    /// </summary>
    private async Task<string?> RefreshAsync()
    {
        _status.Begin();
        try
        {
            return await RefreshAndRedrawAsync().ConfigureAwait(false);
        }
        finally
        {
            _status.End();
        }
    }

    /// <summary>Refresh, redraw, then the failure text (null on success).</summary>
    private async Task<string?> RefreshAndRedrawAsync()
    {
        bool ok;
        try
        {
            ok = await _currencyService.ForceRefreshAsync().ConfigureAwait(false) == SyncStatus.Ok;
        }
#pragma warning disable CA1031 // Reported as "Couldn't refresh rates"; the page still redraws (cache kept).
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Rates refresh failed: {ex.Message}");
            ok = false;
        }

        try
        {
            if (ok) _onSucceeded?.Invoke();
            _onRefreshed();
        }
#pragma warning disable CA1031 // Redraw only: the refresh itself is done.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Redraw after refresh failed: {ex.Message}");
        }

        return ok ? null : _texts.RefreshFailed;
    }
}
