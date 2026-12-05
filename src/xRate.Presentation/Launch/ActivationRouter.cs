namespace xRate.Presentation.Launch;

/// <summary>
/// Route of an activation (pure, UI-free):
/// <list type="bullet">
/// <item>command (Jump List task): its route; at launch, the compact window is already the start window
/// (<see cref="StartCommandOf"/>), so nothing more;</item>
/// <item>demo: commands ignored (the demo never reads a URI), the request is handled as a pair-less one;</item>
/// <item>at launch without a pair: nothing more (the start window is shown);</item>
/// <item>otherwise: main window + pair (<see cref="ActivationRoute.OpenPair"/>; main window only without a pair).</item>
/// </list>
/// </summary>
public static class ActivationRouter
{
    /// <param name="request">Request read from the activation; null = none.</param>
    /// <param name="isInitial">True for the activation that launched the process (start window already shown).</param>
    /// <param name="isDemo">Demo launch (commands ignored).</param>
    public static ActivationRoute Route(ActivationRequest? request, bool isInitial, bool isDemo)
    {
        request ??= ActivationRequest.None;

        if (!isDemo && request.HasCommand)
        {
            return request.Command switch
            {
                ActivationCommand.CompactWindow => isInitial ? ActivationRoute.None : ActivationRoute.CompactWindow,
                ActivationCommand.QuickConvert => ActivationRoute.QuickConvert,
                ActivationCommand.ConvertClipboard => ActivationRoute.ConvertClipboard,
                _ => isInitial ? ActivationRoute.None : ActivationRoute.OpenPair,
            };
        }

        if (isInitial && !request.HasPair) return ActivationRoute.None;
        return ActivationRoute.OpenPair;
    }

    /// <summary>
    /// Command that changes the start window of the launch: <see cref="ActivationCommand.CompactWindow"/> (compact
    /// window instead of the main one); <see cref="ActivationCommand.None"/> for anything else and always in demo.
    /// </summary>
    public static ActivationCommand StartCommandOf(ActivationRequest? request, bool isDemo) =>
        !isDemo && request?.Command == ActivationCommand.CompactWindow ? ActivationCommand.CompactWindow : ActivationCommand.None;
}
