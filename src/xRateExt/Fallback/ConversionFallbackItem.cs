using System;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Core.Parsing;
using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Search;
using xRateExt.Helpers;
using xRateExt.Hosting;
using xRateExt.Items;
using xRateExt.Search;

namespace xRateExt.Fallback;

/// <summary>
/// Conversion shown outside the xRate page, in the Command Palette root results: only a valid
/// conversion that names a currency itself ("100 usd", "1 btc to eur"), computed from the shared cache alone.
/// <see cref="UpdateQuery"/> runs on each keystroke of the root search: no network call, no write.
/// Enter copies the result (same text as "Copy Result").
/// Fee and custom rates of preferences.json applied (named in the subtitle); a dated query is shown only
/// when its dated rates are already in memory, never with today's rate. Those dated rates are fetched in the
/// background once typing pauses (<see cref="FallbackDatedPrefetch"/>), then the item shows the conversion.
/// An empty cache (just installed) triggers one silent background preload (<see cref="PaletteCacheWarmup"/>),
/// after which the current query is shown; the keystrokes themselves stay cache only.
/// Several targets ("100 usd to eur, gbp, jpy"): this item shows the first one, two extra items (slots 1 and 2,
/// stable ids) the 2nd and 3rd ones. The items share one <see cref="FallbackQuerySession"/>: the query is computed
/// once per keystroke, and the warm-up and dated prefetch refresh every slot.
/// </summary>
internal sealed partial class ConversionFallbackItem : FallbackCommandItem
{
    private readonly FallbackQuerySession _session;
    private readonly int _slot; // 0: first target (v1 item); 1, 2: extra targets
    private readonly string _id; // stable id, carried by every command of the item (pinning, history of the host)
    private readonly object _gate = new(); // taken before the session's lock, never after
    private string _query = string.Empty; // current root search; guarded by _gate

    public ConversionFallbackItem(PaletteHost host)
        : this(host, 0, ExtensionIdentity.FallbackCommandId)
    {
    }

    /// <summary>
    /// Item of the target at <paramref name="slot"/> (0: first target, the v1 item; 1 and 2: 2nd and 3rd targets of
    /// "100 usd to eur, gbp, jpy"), with its own evaluation of the root search.
    /// </summary>
    public ConversionFallbackItem(PaletteHost host, int slot, string id)
        : this(host, new FallbackQuerySession(host), slot, id)
    {
    }

    /// <summary>
    /// Item of the target at <paramref name="slot"/> over the evaluation shared with the other slots. An extra slot is
    /// hidden when its target does not convert, whatever the other targets do.
    /// </summary>
    public ConversionFallbackItem(PaletteHost host, FallbackQuerySession session, int slot, string id)
        : base(new NoOpCommand { Id = id }, slot == 0 ? host.Texts.FallbackSubtitle : host.Texts.FallbackExtraTarget(slot + 1), id)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(slot);
        ArgumentNullException.ThrowIfNull(session);
        _session = session;
        _slot = slot;
        _id = id;
        Title = string.Empty;
        Subtitle = string.Empty;
        Icon = IconHelpers.FromRelativePath("Assets\\icon.png");
        _session.Updated += OnSessionUpdated;
    }

    public override void UpdateQuery(string query)
    {
        try
        {
            lock (_gate)
            {
                _query = query ?? string.Empty;
                Refresh();
            }
        }
#pragma warning disable CA1031 // Never let an exception reach the Command Palette host.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Fallback conversion failed: {ex.Message}");
            SafeHide();
        }
    }

    /// <summary>Shows the current query, or hides the item. Caller holds <see cref="_gate"/>.</summary>
    private void Refresh()
    {
        if (!TryShow(_session.Evaluate(_query))) Hide();
    }

    private bool TryShow(FallbackEvaluation? evaluation)
    {
        if (evaluation is null) return false;
        if (RowOf(evaluation.Result) is not { Kind: PaletteRowKind.Result, Primary.Text: { } copy } row) return false;

        Show(row, copy, evaluation.Rates, evaluation.Context);
        return true;
    }

    /// <summary>
    /// Row of this slot: the first row of a successful result for slot 0 (as before); for an extra slot, its target's
    /// row by index, shown even when an earlier target failed (missing rate).
    /// </summary>
    private PaletteRow? RowOf(AdjustedResult result)
    {
        if (_slot == 0)
        {
            return result.Computation.Status == QueryEvaluationStatus.Success && result.Rows.Count > 0 ? result.Rows[0] : null;
        }

        return result.TargetSlots.Count > _slot ? result.TargetSlots[_slot] : null;
    }

    /// <summary>Shows <paramref name="row"/>: Enter copies <paramref name="copy"/>.</summary>
    private void Show(PaletteRow row, string copy, PaletteRateSet rates, PaletteContext context)
    {
        var (icon, title) = CurrencyIconProvider.Resolve(row.Icon?.Value, row.Title, "");
        string separator = context.Texts.Sync.Separator;

        Title = title;
        // Still stale after the reload: tell when the rates date from, as the extension page does.
        string subtitle = row.Subtitle;
        // A fallback item has no tags: fee, custom rate and rate date go to the subtitle.
        foreach (PaletteTag tag in row.Tags) subtitle = string.IsNullOrEmpty(subtitle) ? tag.Text : $"{subtitle}{separator}{tag.Text}";
        if (rates.Sync is { } sync && sync.IsStaleAt(DateTime.UtcNow))
        {
            subtitle = SyncInfoPresenter.AppendSuffix(subtitle, SyncInfoPresenter.BuildSuffix(sync, context.Texts.Sync), separator);
        }

        Subtitle = string.IsNullOrEmpty(subtitle) ? context.Texts.FallbackSubtitle : $"{subtitle}{separator}{context.Texts.FallbackSubtitle}";
        Icon = icon;
        // Same stable id as the item: the host keys pinning and its recent commands on Command.Id.
        Command = new CopyTextCommand(copy)
        {
            Id = _id,
            Name = row.Primary.Name,
            Result = CommandResult.ShowToast(new ToastArgs { Message = context.Texts.CopiedToClipboard, Result = CommandResult.Dismiss() }),
        };
    }

    /// <summary>
    /// New rates in memory (empty cache preloaded, or the dated rates of <paramref name="query"/> fetched): the current
    /// root search is shown again if it is still <paramref name="query"/> (null: any query).
    /// </summary>
    private void OnSessionUpdated(string? query)
    {
        try
        {
            lock (_gate)
            {
                if (query is not null && !string.Equals(_query, query, StringComparison.Ordinal)) return;
                Refresh();
            }
        }
#pragma warning disable CA1031 // Background callback.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Fallback conversion after new rates failed: {ex.Message}");
        }
    }

    private void SafeHide()
    {
        try
        {
            Hide();
        }
#pragma warning disable CA1031 // Never let an exception reach the Command Palette host.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Fallback hide failed: {ex.Message}");
        }
    }

    /// <summary>An empty title hides the fallback item.</summary>
    private void Hide()
    {
        if (Title.Length == 0) return;
        Title = string.Empty;
        Subtitle = string.Empty;
        Command = new NoOpCommand { Id = _id };
    }
}
