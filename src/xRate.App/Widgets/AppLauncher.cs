using System;
using System.Threading.Tasks;
using Windows.System;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Launch;

namespace xRate.App.Widgets;

/// <summary>
/// Opens xRate from the headless widget provider by launching its protocol (<c>xrate://pair?base=EUR&amp;quote=USD</c>,
/// or <c>xrate://open</c> without a pair): Windows starts the app or redirects to the running instance.
/// </summary>
public sealed class AppLauncher : IAppLauncher
{
    public async Task OpenAsync(ActivationRequest request)
    {
        try
        {
            var uri = ActivationParser.ToProtocolUri(request ?? ActivationRequest.None);
            await Launcher.LaunchUriAsync(uri);
        }
        catch
        {
            // Never throws (contract).
        }
    }
}
