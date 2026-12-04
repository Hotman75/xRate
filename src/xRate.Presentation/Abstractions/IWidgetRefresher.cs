namespace xRate.Presentation.Abstractions;

/// <summary>Pushes fresh content to every xRate widget pinned in the Windows Widgets board, implemented by the app.</summary>
public interface IWidgetRefresher
{
    /// <summary>Updates all active widgets; no-op when there is none (or no Widgets board). Never throws.</summary>
    Task RefreshAllAsync(CancellationToken ct);
}
