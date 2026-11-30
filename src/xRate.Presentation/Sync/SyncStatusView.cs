namespace xRate.Presentation.Sync;

/// <summary>What the "last sync" row displays.</summary>
/// <param name="Text">Row text ("Rates from 29/11 · synced 2 min ago").</param>
/// <param name="Badge">Badge before the text.</param>
/// <param name="BadgeText">Badge text ("Offline", "Update failed"); empty without badge.</param>
/// <param name="IsVeryStale">True when the last sync is unknown or older than <see cref="SyncStatusBuilder.VeryStaleAfter"/>.</param>
public readonly record struct SyncStatusView(string Text, SyncBadgeKind Badge, string BadgeText, bool IsVeryStale);
