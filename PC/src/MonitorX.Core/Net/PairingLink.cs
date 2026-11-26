using System.Net;

namespace MonitorX.Core.Net;

/// <summary>
/// The text inside the pairing QR code: monitorx://connect?h=192.168.1.20,10.0.0.5&amp;p=27183&amp;k=123456
/// (h = PC addresses to try in order, p = port, k = pairing code). The phone app parses the same format.
/// </summary>
public static class PairingLink
{
    public static string Build(IEnumerable<IPAddress> addresses, int port, string pin) =>
        $"monitorx://connect?h={string.Join(',', addresses.Select(a => a.ToString()))}&p={port}&k={pin}";

    public static bool TryParse(string text, out List<string> hosts, out int port, out string pin)
    {
        hosts = [];
        port = 0;
        pin = "";
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || uri.Scheme != "monitorx") return false;

        var query = System.Web.HttpUtility.ParseQueryString(uri.Query);
        hosts = (query["h"] ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        pin = query["k"] ?? "";
        return hosts.Count > 0 && int.TryParse(query["p"], out port) && port is > 0 and < 65536;
    }
}
