using System;
using Microsoft.CommandPalette.Extensions;
using xRate.Core.Currencies;

namespace xRateExt.Commands;

/// <summary>
/// Extra pages reachable from the rows (home links, row menus), resolved on use so that the pages may build the
/// factory themselves (no construction cycle).
/// </summary>
/// <param name="History">History page of a pair (OpenHistory): base, quote.</param>
/// <param name="RecentConversions">Recent conversions page (OpenRecentConversions).</param>
/// <param name="Alerts">Rate alerts page (OpenAlerts).</param>
/// <param name="Clipboard">Convert clipboard page (OpenClipboard).</param>
/// <param name="Fees">Fees page (OpenFees).</param>
/// <param name="Main">Main "xRate" page (OpenMain); null: that action is a no-op.</param>
internal sealed record PaletteLinkedPages(
    Func<CurrencyCode, CurrencyCode, ICommand> History,
    Func<ICommand> RecentConversions,
    Func<ICommand> Alerts,
    Func<ICommand> Clipboard,
    Func<ICommand> Fees,
    Func<ICommand>? Main = null);
