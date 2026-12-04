namespace xRate.Presentation.Abstractions;

/// <summary><see cref="IWidgetRefresher"/> that updates nothing (demo mode, tests, no Widgets board).</summary>
public sealed class NullWidgetRefresher : IWidgetRefresher
{
    public static NullWidgetRefresher Instance { get; } = new();

    public Task RefreshAllAsync(CancellationToken ct) => Task.CompletedTask;
}
