using System.Net;
using System.Net.Sockets;
using MonitorX.Core.Net;
using MonitorX.Core.Protocol;
using MonitorX.Core.Protocol.Messages;

namespace MonitorX.Core.Tests.Net;

/// <summary>Plays the part of the phone against the real PC server.</summary>
public class SessionServerTests
{
    private static int FreePort()
    {
        var l = new TcpListener(IPAddress.Loopback, 0);
        l.Start();
        int port = ((IPEndPoint)l.LocalEndpoint).Port;
        l.Stop();
        return port;
    }

    private static async Task<(TcpClient Client, HelloAck? Ack)> ConnectAsync(int port, string? pin)
    {
        var client = new TcpClient { NoDelay = true };
        await client.ConnectAsync(IPAddress.Loopback, port);
        var hello = new HelloMessage("dev", "Pixel Test", 2400, 1080, 420, "1.0", pin);
        var stream = client.GetStream();
        await FrameCodec.WriteAsync(stream, MessageType.Hello, Json.Serialize(hello));
        var frame = await FrameCodec.ReadAsync(stream);
        return (client, frame is { Type: MessageType.HelloAck } f ? Json.Deserialize<HelloAck>(f.Payload) : null);
    }

    [Fact]
    public async Task Handshake_Video_Touch_And_Camera_Flow()
    {
        int port = FreePort();
        using var server = new SessionServer(() => "123456", "TESTPC");
        var accepted = new TaskCompletionSource<PhoneSession>();
        server.SessionAccepted += s => accepted.TrySetResult(s);
        server.Start(port);

        var (client, ack) = await ConnectAsync(port, null); // loopback = USB path, no PIN needed
        using var _ = client;
        Assert.True(ack!.Ok);
        Assert.Equal("TESTPC", ack.PcName);

        var session = await accepted.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(2400, session.Hello.ScreenWidth);
        Assert.True(session.IsLoopback);

        // PC → phone: config + video
        session.SendJson(MessageType.Config, new ConfigMessage(1920, 864, 60, 8000, true));
        session.SendVideo(VideoFlags.KeyFrame | VideoFlags.HasConfig, 42, new byte[] { 0, 0, 0, 1, 0x65 });
        var stream = client.GetStream();
        var cfg = await FrameCodec.ReadAsync(stream);
        Assert.Equal(MessageType.Config, cfg!.Value.Type);
        var vid = await FrameCodec.ReadAsync(stream);
        Assert.Equal(MessageType.Video, vid!.Value.Type);
        Assert.True(VideoPacket.TryParse(vid.Value.Payload, out var flags, out var pts, out var data));
        Assert.Equal(VideoFlags.KeyFrame | VideoFlags.HasConfig, flags);
        Assert.Equal(42, pts);
        Assert.Equal(5, data.Length);

        // phone → PC: touch + camera frame
        var touch = new TaskCompletionSource<TouchMessage>();
        var camera = new TaskCompletionSource<byte[]>();
        session.TouchReceived += t => touch.TrySetResult(t);
        session.CameraFrameReceived += f => camera.TrySetResult(f);
        await FrameCodec.WriteAsync(stream, MessageType.Touch, Json.Serialize(new TouchMessage("down", 0.25f, 0.75f)));
        await FrameCodec.WriteAsync(stream, MessageType.CameraFrame, new byte[] { 1, 0xFF, 0xD8 });
        var t = await touch.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal("down", t.Action);
        Assert.Equal(0.25f, t.X);
        Assert.Equal(new byte[] { 1, 0xFF, 0xD8 }, await camera.Task.WaitAsync(TimeSpan.FromSeconds(5)));

        await session.DisposeAsync();
    }

    [Fact]
    public async Task FileList_RoundTripsThroughSession()
    {
        int port = FreePort();
        using var server = new SessionServer(() => "123456");
        var accepted = new TaskCompletionSource<PhoneSession>();
        server.SessionAccepted += s => accepted.TrySetResult(s);
        server.Start(port);

        var (client, _) = await ConnectAsync(port, null);
        using var _c = client;
        var session = await accepted.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var stream = client.GetStream();

        var listTask = session.ListFilesAsync("");
        var req = await FrameCodec.ReadAsync(stream);
        Assert.Equal(MessageType.FileListReq, req!.Value.Type);
        var reply = new FileListResponse("/storage/emulated/0", [new FileEntry("DCIM", true, 0, 0), new FileEntry("a.txt", false, 12, 1)], null);
        await FrameCodec.WriteAsync(stream, MessageType.FileListResp, Json.Serialize(reply));
        var list = await listTask;
        Assert.Equal(2, list.Entries.Count);

        // download: two chunks, the second flagged "last"
        var target = new MemoryStream();
        var dl = session.DownloadAsync("/storage/emulated/0/a.txt", target);
        await FrameCodec.ReadAsync(stream); // FileGet
        await FrameCodec.WriteAsync(stream, MessageType.FileData, new byte[] { 0, 1, 2, 3 });
        await FrameCodec.WriteAsync(stream, MessageType.FileData, new byte[] { 1, 4, 5 });
        await dl.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(new byte[] { 1, 2, 3, 4, 5 }, target.ToArray());

        await session.DisposeAsync();
    }

    [Fact]
    public async Task LoopbackIsTrusted_EvenWithWrongPin()
    {
        // USB connections arrive from 127.0.0.1 and skip the pairing code.
        int port = FreePort();
        using var server = new SessionServer(() => "123456");
        server.Start(port);
        var (client, ack) = await ConnectAsync(port, "000000");
        using var _ = client;
        Assert.True(ack!.Ok);
    }

    [Fact]
    public async Task SlowLink_DropsDeltaFramesUntilNextKeyframe()
    {
        int port = FreePort();
        using var server = new SessionServer(() => "1");
        var accepted = new TaskCompletionSource<PhoneSession>();
        server.SessionAccepted += s => accepted.TrySetResult(s);
        server.Start(port);
        var (client, _) = await ConnectAsync(port, null);
        using var _c = client;
        var session = await accepted.Task.WaitAsync(TimeSpan.FromSeconds(5));

        // The test client never reads, so the socket buffers fill and the queue backs up.
        var big = new byte[2 * 1024 * 1024];
        for (int i = 0; i < 40; i++) session.SendVideo(VideoFlags.None, i, big);
        Assert.True(session.DroppedVideoFrames > 0);
        await session.DisposeAsync();
    }
}
