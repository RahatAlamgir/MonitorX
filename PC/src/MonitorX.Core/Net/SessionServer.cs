using System.Net;
using System.Net.Sockets;
using MonitorX.Core.Protocol;
using MonitorX.Core.Protocol.Messages;

namespace MonitorX.Core.Net;

/// <summary>Accepts phone connections (USB via adb reverse, or Wi-Fi) and performs the Hello handshake.</summary>
public sealed class SessionServer : IDisposable
{
    private readonly Func<string> _pin;
    private readonly string _pcName;
    private TcpListener? _listener;
    private CancellationTokenSource? _cts;

    public event Action<PhoneSession>? SessionAccepted;
    public event Action<string>? Log;

    public SessionServer(Func<string> pinProvider, string? pcName = null)
    {
        _pin = pinProvider;
        _pcName = pcName ?? Environment.MachineName;
    }

    public void Start(int port)
    {
        Stop();
        _cts = new CancellationTokenSource();
        _listener = new TcpListener(IPAddress.Any, port);
        _listener.Start();
        _ = Task.Run(() => AcceptLoop(_listener, _cts.Token));
        Log?.Invoke($"Listening on port {port}.");
    }

    private async Task AcceptLoop(TcpListener listener, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            TcpClient client;
            try { client = await listener.AcceptTcpClientAsync(ct).ConfigureAwait(false); }
            catch (Exception) { return; }
            client.NoDelay = true;
            // A small send buffer makes a slow Wi-Fi link show up in our own queue (where old frames get dropped)
            // instead of silently piling up inside Windows as seconds of delay.
            client.SendBufferSize = 128 * 1024;
            _ = Task.Run(() => Handshake(client, ct), ct);
        }
    }

    private async Task Handshake(TcpClient client, CancellationToken ct)
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));
            var stream = client.GetStream();

            var frame = await FrameCodec.ReadAsync(stream, timeout.Token).ConfigureAwait(false);
            var hello = frame is { Type: MessageType.Hello } f ? Json.Deserialize<HelloMessage>(f.Payload) : null;
            if (hello == null) { client.Close(); return; }

            bool loopback = (client.Client.RemoteEndPoint as IPEndPoint) is { } ep && IPAddress.IsLoopback(ep.Address);
            bool pinOk = loopback || string.Equals(hello.Pin, _pin(), StringComparison.Ordinal);
            var ack = new HelloAck(pinOk, _pcName, pinOk ? null : "Wrong pairing code.");
            await FrameCodec.WriteAsync(stream, MessageType.HelloAck, Json.Serialize(ack), ct).ConfigureAwait(false);

            if (!pinOk)
            {
                Log?.Invoke($"Rejected {client.Client.RemoteEndPoint}: wrong pairing code.");
                client.Close();
                return;
            }

            var session = new PhoneSession(client, hello);
            session.Start();
            SessionAccepted?.Invoke(session);
        }
        catch (Exception ex)
        {
            Log?.Invoke($"Handshake failed: {ex.Message}");
            try { client.Close(); } catch (Exception) { }
        }
    }

    public void Stop()
    {
        try { _cts?.Cancel(); } catch (ObjectDisposedException) { }
        try { _listener?.Stop(); } catch (Exception) { }
        _listener = null;
    }

    public void Dispose() { Stop(); _cts?.Dispose(); }
}
