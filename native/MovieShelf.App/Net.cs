using Windows.Networking.Connectivity;

namespace MovieShelf.App;

/// <summary>What Windows knows about the connection.</summary>
internal static class Net
{
    /// <summary>True when the user or the provider marked the connection as metered, limited or roaming. False when unknown.</summary>
    public static bool Metered
    {
        get
        {
            try
            {
                var cost = NetworkInformation.GetInternetConnectionProfile()?.GetConnectionCost();
                return cost != null && (cost.NetworkCostType is NetworkCostType.Fixed or NetworkCostType.Variable || cost.Roaming || cost.OverDataLimit);
            }
            catch (System.Runtime.InteropServices.COMException) { return false; }
        }
    }
}
