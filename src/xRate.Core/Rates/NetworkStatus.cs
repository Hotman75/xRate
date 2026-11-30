using Windows.Networking.Connectivity;

namespace xRate.Core.Rates;

/// <summary>Internet connectivity as reported by Windows.</summary>
internal static class NetworkStatus
{
    /// <summary>True when Windows reports internet access; false on any error.</summary>
    public static bool IsInternetAvailable()
    {
        try
        {
            var profile = NetworkInformation.GetInternetConnectionProfile();
            return profile != null && profile.GetNetworkConnectivityLevel() == NetworkConnectivityLevel.InternetAccess;
        }
        catch { return false; }
    }
}
