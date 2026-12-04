using xRate.Core.Currencies;
using xRate.Core.Settings;

namespace xRate.Presentation.Board;

/// <summary>
/// Temporary currencies (docs/v2/RETOURS-TESTS.md §1.3): shown at the head of the list for a spontaneous look-up,
/// kept until the app closes, never written to the preferences.
/// <list type="bullet">
/// <item>Rows = temporary currencies (most recent first), then favorites; both feed the rates and the 7-day curves.</item>
/// <item>Invariant restored by <see cref="PruneTemporaries"/>: a temporary currency is never the source nor a favorite.</item>
/// <item>Typed target (D3, D4): a target typed in the source text selects the row, or adds a provisional temporary
/// currency, replaced while the text keeps extending (<see cref="TypedTargetRule"/>).</item>
/// <item>Only a favorite selection is persisted; <see cref="_lastFavoriteSelected"/> keeps the last one.</item>
/// </list>
/// </summary>
public sealed partial class BoardController
{
    private readonly TemporaryList _temporaries = new();
    // Last favorite selected (persisted selection); the selection falls back to it when a temporary currency closes.
    private CurrencyCode? _lastFavoriteSelected;
    // Target typed in the previous source text (D3): a target acts only when it changes.
    private CurrencyCode? _typedTarget;
    // Temporary currency created by typing, still provisional while the text extends its creation text (D4).
    private ProvisionalTemporary? _provisional;
    // A typed target could not be shown: temporary currencies full.
    private bool _temporaryLimitReached;

    public ShowCurrencyResult ShowTemporary(CurrencyCode code)
    {
        if (_disposed) return ShowCurrencyResult.InvalidCode;
        if (FavoritesManager.NormalizeCode(code.Value) is not { } normalized
            || !CurrencyCode.TryParse(normalized, out var parsed)) return ShowCurrencyResult.InvalidCode;
        if (parsed == _source) return ShowCurrencyResult.IsSource;

        ShowCurrencyResult result;
        if (IndexOfFavorite(parsed) >= 0) result = ShowCurrencyResult.AlreadyFavorite;
        else if (_temporaries.Contains(parsed)) result = ShowCurrencyResult.AlreadyTemporary;
        else if (_temporaries.IsFull) return ShowCurrencyResult.LimitReached;
        else
        {
            _temporaries.AddFirst(InfoOf(parsed));
            _temporaryLimitReached = false;
            result = ShowCurrencyResult.Shown;
        }

        // Shown again explicitly: a provisional temporary is adopted and no longer replaced by typing (D4).
        if (result == ShowCurrencyResult.AlreadyTemporary) ConfirmProvisional(parsed);
        if (_selected != parsed) SelectRow(parsed);
        Publish();
        if (result == ShowCurrencyResult.Shown) StartSparklines();
        return result;
    }

    public bool RemoveTemporary(CurrencyCode code)
    {
        if (_disposed || !_temporaries.Remove(code)) return false;

        ForgetTemporary(code);
        _temporaryLimitReached = false;
        // The loaded curves still cover the remaining rows: nothing to reload.
        Publish();
        return true;
    }

    // ---- Rows ----

    /// <summary>Displayed rows: temporary currencies first, then favorites.</summary>
    private List<CurrencyInfo> Rows()
    {
        var rows = new List<CurrencyInfo>(_temporaries.Count + _favorites.Count);
        rows.AddRange(_temporaries.Items);
        rows.AddRange(_favorites);
        return rows;
    }

    /// <summary>True when <paramref name="code"/> is a displayed row (temporary or favorite).</summary>
    private bool IsRow(CurrencyCode code) => _temporaries.Contains(code) || IndexOfFavorite(code) >= 0;

    /// <summary>Selects a displayed row; a favorite selection is remembered and persisted.</summary>
    private void SelectRow(CurrencyCode code)
    {
        _selected = code;
        if (IndexOfFavorite(code) < 0) return;
        _lastFavoriteSelected = code;
        string value = code.Value;
        Persist(p => new FavoritesManager(p).Select(value));
    }

    /// <summary>Selection after the selected temporary currency left: last selected favorite, otherwise the first row.</summary>
    private CurrencyCode? FallbackSelection()
    {
        if (_lastFavoriteSelected is { } favorite && IndexOfFavorite(favorite) >= 0) return favorite;
        if (_temporaries.Count > 0) return _temporaries.Items[0].Code;
        return _favorites.Count > 0 ? _favorites[0].Code : null;
    }

    /// <summary>Favorite selection to hand to <see cref="FavoritesManager"/> (the selection itself, or the last favorite).</summary>
    private CurrencyCode? SelectedFavorite() =>
        _selected is { } selected && IndexOfFavorite(selected) >= 0 ? selected : _lastFavoriteSelected;

    private CurrencyInfo InfoOf(CurrencyCode code) =>
        _catalog.TryGet(code.Value, out var info) ? info : new CurrencyInfo(code, code.Value, CurrencyKind.Fiat, null);

    /// <summary>
    /// Restores the invariant after a change of source or favorites: a temporary currency is never the source nor a
    /// favorite. A removed temporary currency loses its pin, provisional state and selection. True when one was removed.
    /// </summary>
    private bool PruneTemporaries()
    {
        var removed = _temporaries.RemoveWhere(code => code == _source || IndexOfFavorite(code) >= 0);
        foreach (var code in removed)
        {
            // Became a favorite: still displayed, the selection and the pin stay on it.
            if (IndexOfFavorite(code) >= 0)
            {
                if (_provisional?.Code == code) _provisional = null;
                continue;
            }
            ForgetTemporary(code);
        }
        if (removed.Count > 0) _temporaryLimitReached = false;
        return removed.Count > 0;
    }

    /// <summary>A temporary currency left the list: provisional state, pin and selection follow.</summary>
    private void ForgetTemporary(CurrencyCode code)
    {
        if (_provisional?.Code == code) _provisional = null;
        if (_pin is { } pin && pin.Code == code) DropPin();
        if (_selected == code) _selected = FallbackSelection();
    }

    // ---- Typed target ----

    /// <summary>Startup: the target of the remembered text only initializes <see cref="_typedTarget"/> (D3).</summary>
    private void InitializeTypedTarget(CurrencyCode? target) => _typedTarget = target;

    /// <summary>
    /// Target typed in the source text (§1.3 "Saisie"), after the source change of the same text. True when a temporary
    /// currency was added (curves to load).
    /// <list type="number">
    /// <item>A text that no longer extends the provisional temporary's text confirms it.</item>
    /// <item>Same target as the previous text: nothing (editing the amount neither re-selects nor re-creates a closed one).</item>
    /// <item>Target already displayed (favorite or temporary): selected.</item>
    /// <item>Otherwise the provisional temporary is replaced; the new one is added at the head, selected and provisional.
    /// Temporary currencies full: <see cref="BoardState.TemporaryLimitReached"/>.</item>
    /// </list>
    /// </summary>
    private bool ApplyTypedTarget(CurrencyCode? target, string text)
    {
        if (_provisional is { } provisional && !TypedTargetRule.Extends(provisional.Text, text)) _provisional = null;
        if (target == _typedTarget) return false;

        _typedTarget = target;
        _temporaryLimitReached = false;
        if (target is not { } code || code == _source) return false;

        if (IsRow(code))
        {
            if (_selected != code) SelectRow(code);
            return false;
        }

        if (_provisional is { } replaced)
        {
            _temporaries.Remove(replaced.Code);
            ForgetTemporary(replaced.Code);
        }
        if (_temporaries.IsFull)
        {
            _temporaryLimitReached = true;
            return false;
        }

        _temporaries.AddFirst(InfoOf(code));
        _provisional = new ProvisionalTemporary(code, text);
        SelectRow(code);
        return true;
    }

    /// <summary>
    /// The user adopted <paramref name="code"/> (selection, amount edit, shown again): if it is the provisional temporary,
    /// it is confirmed and the next typed target no longer replaces it (D4).
    /// </summary>
    private void ConfirmProvisional(CurrencyCode code)
    {
        if (_provisional?.Code == code) _provisional = null;
    }

    /// <summary>Temporary currency created by typing, with the text that created it.</summary>
    private sealed record ProvisionalTemporary(CurrencyCode Code, string Text);
}
