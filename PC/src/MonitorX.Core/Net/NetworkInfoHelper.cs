using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace MonitorX.Core.Net;

public static class NetworkInfoHelper
{
    private static readonly string[] VirtualAdapterHints = ["vEthernet", "VirtualBox", "VMware", "Hyper-V", "WSL", "Virtual", "Loopback", "Bluetooth"];

    /// <summary>
    /// IPv4 addresses of this PC that a phone on the same Wi-Fi could use. Real networks (those with a
    /// router/gateway) come first; virtual adapters and self-assigned 169.254.x.x addresses are left out.
    /// </summary>
    public static List<IPAddress> LocalAddresses() => Interfaces().OrderByDescending(i => i.HasGateway).Select(i => i.Address).ToList();

    /// <summary>Directed broadcast addresses (e.g. 192.168.1.255) for each active network.</summary>
    public static List<IPAddress> BroadcastAddresses() =>
        Interfaces().Select(i => Broadcast(i.Address, i.Mask)).ToList();

    public static IPAddress Broadcast(IPAddress address, IPAddress mask)
    {
        var a = address.GetAddressBytes();
        var m = mask.GetAddressBytes();
        var b = new byte[4];
        for (int i = 0; i < 4; i++) b[i] = (byte)(a[i] | ~m[i]);
        return new IPAddress(b);
    }

    private static IEnumerable<(IPAddress Address, IPAddress Mask, bool HasGateway)> Interfaces()
    {
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.OperationalStatus != OperationalStatus.Up) continue;
            if (nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
            string label = nic.Name + " " + nic.Description;
            if (VirtualAdapterHints.Any(h => label.Contains(h, StringComparison.OrdinalIgnoreCase))) continue;

            var props = nic.GetIPProperties();
            bool gateway = props.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any));
            foreach (var ua in props.UnicastAddresses)
            {
                if (ua.Address.AddressFamily != AddressFamily.InterNetwork || ua.IPv4Mask == null) continue;
                var b = ua.Address.GetAddressBytes();
                if (b[0] == 169 && b[1] == 254) continue; // self-assigned, not a real network
                yield return (ua.Address, ua.IPv4Mask, gateway);
            }
        }
    }
}
