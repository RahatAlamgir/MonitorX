using System.Net;
using System.Net.Sockets;
using System.Threading.Channels;
using MonitorX.Core.Protocol;
using MonitorX.Core.Protocol.Messages;

namespace MonitorX.Core.Net;

/// <summary>One connected phone: sends video/control, receives camera, touch, stats and file replies.</summary>
public sealed partial class PhoneSession : IAsyncDisposable
{
    private const int MaxQueuedVideoFrames = 3;
    private const long MaxQueuedBytes = 8 * 1024 * 1024;

    private readonly TcpClient _client;
    private readonly NetworkStream _stream;
    private readonly Channel<OutItem> _outbox = Channel.CreateUnbounded<OutItem>(new UnboundedChannelOptions { SingleReader = true });
    private readonly CancellationTokenSource _cts = new();
    private int _queuedVideo;
    private long _queuedBytes;
    private volatile bool _waitForKeyFrame;
    private int _closed;

    private readonly record struct OutItem(byte[] Data, bool IsVideo);

    public HelloMessage Hello { get; }
    public bool IsLoopback { get; }
    public string RemoteName { get; }
    public long DroppedVideoFrames { get; private set; }

    /// <summary>Latest measured round-trip time to the phone, in ms (0 until the first reply).</summary>
    public int RoundTripMs { get; private set; }

    /// <summary>Sends a timestamped ping; the phone echoes it back and <see cref="RoundTripMs"/> is updated.</summary>
    public void SendPing()
    {
        var payload = new byte[8];
        System.Buffers.Binary.BinaryPrimitives.WriteInt64BigEndian(payload, System.Diagnostics.Stopwatch.GetTimestamp());
        Send(MessageType.Ping, payload);
    }

    public event Action<byte[]>? CameraFrameReceived;
    public event Action<TouchMessage>? TouchReceived;
    public event Action<StatsMessage>? StatsReceived;
    public event Action? Closed;

    public PhoneSession(TcpClient client, HelloMessage hello)
    {
        _client = client;
        _stream = client.GetStream();
        Hello = hello;
        var ep = client.Client.RemoteEndPoint as IPEndPoint;
        IsLoopback = ep != null && IPAddress.IsLoopback(ep.Address);
        RemoteName = string.IsNullOrWhiteSpace(hello.Model) ? hello.Device : hello.Model;
    }

    public void Start()
    {
        _ = Task.Run(WriteLoop);
        _ = Task.Run(ReadLoop);
    }

    // ---- sending ----

    public void Send(MessageType type, ReadOnlySpan<byte> payload) => Enqueue(FrameCodec.Encode(type, payload), isVideo: false);

    public void SendJson<T>(MessageType type, T message) => Send(type, Json.Serialize(message));

    /// <summary>Queues one video frame. If the link is slow, delta frames are dropped until the next keyframe.</summary>
    public void SendVideo(VideoFlags flags, long ptsUs, ReadOnlySpan<byte> data)
    {
        bool key = (flags & VideoFlags.KeyFrame) != 0;
        if (!key && (_waitForKeyFrame || Volatile.Read(ref _queuedVideo) >= MaxQueuedVideoFrames))
        {
            _waitForKeyFrame = true;
            DroppedVideoFrames++;
            return;
        }
        if (key) _waitForKeyFrame = false;

        Interlocked.Increment(ref _queuedVideo);
        Enqueue(FrameCodec.Encode(MessageType.Video, VideoPacket.Build(flags, ptsUs, data)), isVideo: true);
    }

    private void Enqueue(byte[] frame, bool isVideo)
    {
        Interlocked.Add(ref _queuedBytes, frame.Length);
        if (!_outbox.Writer.TryWrite(new OutItem(frame, isVideo)))
        {
            Interlocked.Add(ref _queuedBytes, -frame.Length);
            if (isVideo) Interlocked.Decrement(ref _queuedVideo);
        }
    }

    private async Task WriteLoop()
    {
        try
        {
            await foreach (var item in _outbox.Reader.ReadAllAsync(_cts.Token).ConfigureAwait(false))
            {
                await _stream.WriteAsync(item.Data, _cts.Token).ConfigureAwait(false);
                Interlocked.Add(ref _queuedBytes, -item.Data.Length);
                if (item.IsVideo) Interlocked.Decrement(ref _queuedVideo);
            }
        }
        catch (Exception) { /* connection gone */ }
        await CloseAsync().ConfigureAwait(false);
    }

    // ---- receiving ----

    private async Task ReadLoop()
    {
        try
        {
            while (!_cts.IsCancellationRequested)
            {
                var frame = await FrameCodec.ReadAsync(_stream, _cts.Token).ConfigureAwait(false);
                if (frame == null || frame.Value.Type == MessageType.Bye) break;
                Dispatch(frame.Value);
            }
        }
        catch (Exception) { /* connection gone */ }
        await CloseAsync().ConfigureAwait(false);
    }

    private void Dispatch(Frame frame)
    {
        switch (frame.Type)
        {
            case MessageType.Ping: Send(MessageType.Pong, frame.Payload); break;
            case MessageType.Pong when frame.Payload.Length == 8:
                long sent = System.Buffers.Binary.BinaryPrimitives.ReadInt64BigEndian(frame.Payload);
                RoundTripMs = (int)((System.Diagnostics.Stopwatch.GetTimestamp() - sent) * 1000 / System.Diagnostics.Stopwatch.Frequency);
                break;
            case MessageType.CameraFrame: CameraFrameReceived?.Invoke(frame.Payload); break;
            case MessageType.Touch:
                var touch = Json.Deserialize<TouchMessage>(frame.Payload);
                if (touch != null) TouchReceived?.Invoke(touch);
                break;
            case MessageType.Stats:
                var stats = Json.Deserialize<StatsMessage>(frame.Payload);
                if (stats != null) StatsReceived?.Invoke(stats);
                break;
            default: HandleFileReply(frame); break;
        }
    }

    // ---- closing ----

    public async Task CloseAsync()
    {
        if (Interlocked.Exchange(ref _closed, 1) != 0) return;
        try { _outbox.Writer.TryComplete(); } catch (InvalidOperationException) { }
        try { _cts.Cancel(); } catch (ObjectDisposedException) { }
        try { _client.Close(); } catch (Exception) { }
        FailPendingFileOps(new IOException("Phone disconnected."));
        Closed?.Invoke();
        await Task.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        try { Send(MessageType.Bye, ReadOnlySpan<byte>.Empty); await Task.Delay(30); } catch (Exception) { }
        await CloseAsync().ConfigureAwait(false);
        _cts.Dispose();
    }
}
