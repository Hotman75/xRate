namespace xRate.Presentation.Launch;

/// <summary>Item of the Jump List as loaded from the shell, reduced to what <see cref="JumpListReconciler"/> compares.</summary>
/// <param name="Arguments">Launch arguments of a task; null for any other kind of item (separator…).</param>
/// <param name="Label">Text shown in the Jump List.</param>
/// <param name="RemovedByUser">True when the user removed the task from the Jump List: it must never be forced back.</param>
public sealed record JumpListItemSnapshot(string? Arguments, string Label, bool RemovedByUser);
