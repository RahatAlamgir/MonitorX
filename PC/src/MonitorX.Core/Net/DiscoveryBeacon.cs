using System.Net;
using System.Net.Sockets;
using System.Text;

namespace MonitorX.Core.Net;

/// <summary>Announces this PC on the local network so the phone app can list it. Format: MONITORX1|name|port.</summary>
public sealed class DiscoveryBeacon : IDisposable
{
    public const int DiscoveryPort = 27184;

    private CancellationTokenSource? _cts;

    public static byte[] BuildMessage(string pcName, int tcpPort) =>
        Encoding.UTF8.GetBytes($"MONITORX1|{pcName.Replace('|', ' ')}|{tcpPort}");

    public void Start(string pcName, int tcpPort)
    {
        Stop();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        var message = BuildMessage(pcName, tcpPort);

        _ = Task.Run(async () =>
        {
            using var udp = new UdpClient { EnableBroadcast = true };
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    foreach (var addr in NetworkInfoHelper.BroadcastAddresses())
                        await udp.SendAsync(message, new IPEndPoint(addr, DiscoveryPort), ct).ConfigureAwait(false);
                    await Task.Delay(2000, ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException) { return; }
                catch (Exception) { await Task.Delay(3000, CancellationToken.None).ConfigureAwait(false); }
            }
        }, ct);
    }

    public void Stop()
    {
        try { _cts?.Cancel(); } catch (ObjectDisposedException) { }
    }

    public void Dispose() { Stop(); _cts?.Dispose(); }
}
