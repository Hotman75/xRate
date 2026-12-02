using System;
using System.Threading.Tasks;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Core.Services;

namespace xRateExt.Helpers;

/// <summary>
/// Forces a refresh of the shared rates cache, then asks the page to redraw.
/// Runs in the background so the palette stays responsive.
/// </summary>
internal sealed partial class RefreshRatesCommand : InvokableCommand
{
    private readonly CurrencyService _currencyService;
    private readonly Action _onRefreshed;

    public RefreshRatesCommand(CurrencyService currencyService, Action onRefreshed)
    {
        _currencyService = currencyService;
        _onRefreshed = onRefreshed;

        this.Id = ExtensionIdentity.RefreshRatesCommandId;
        this.Name = Loc.Get("RefreshRates", "Refresh rates");
        this.Icon = new IconInfo("\uE72C");
    }

    public override ICommandResult Invoke()
    {
        _ = Task.Run(async () =>
        {
            try
            {
                await _currencyService.ForceRefreshAsync();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Rates refresh failed: {ex.Message}");
            }

            _onRefreshed();
        });

        return CommandResult.KeepOpen();
    }
}
