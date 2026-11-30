using xRate.Core.Currencies;
using xRate.Presentation.Board;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Edit session of a favorite row amount (docs/v2/PHASE2.md §A): entry snapshot (restored by Escape)
/// and last text accepted by the controller.
/// </summary>
public sealed class RowEditState
{
    public RowEditState(CurrencyCode row, string entryText, BoardState entrySnapshot)
    {
        Row = row;
        EntryText = entryText ?? string.Empty;
        EntrySnapshot = entrySnapshot ?? throw new ArgumentNullException(nameof(entrySnapshot));
    }

    /// <summary>Edited row.</summary>
    public CurrencyCode Row { get; }

    /// <summary>Text shown when editing started.</summary>
    public string EntryText { get; }

    /// <summary>Board state when editing started (restored by Escape).</summary>
    public BoardState EntrySnapshot { get; }

    /// <summary>Last text accepted by <see cref="IBoardController.SetRowText"/>; null when nothing was applied yet.</summary>
    public string? LastAppliedText { get; private set; }

    /// <summary>True once the controller has recalculated the board from this edit.</summary>
    public bool IsModified => LastAppliedText is not null;

    /// <summary>True when <paramref name="text"/> is the entry text and nothing was recalculated (no-op).</summary>
    public bool IsUnchanged(string text) => !IsModified && string.Equals(text, EntryText, StringComparison.Ordinal);

    /// <summary>True when <paramref name="text"/> is the last text applied by the controller.</summary>
    public bool IsApplied(string text) => IsModified && string.Equals(text, LastAppliedText, StringComparison.Ordinal);

    /// <summary>Records that the controller accepted <paramref name="text"/>.</summary>
    public void MarkApplied(string text) => LastAppliedText = text;
}
