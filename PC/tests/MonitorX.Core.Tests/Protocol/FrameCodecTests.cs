using MonitorX.Core.Protocol;
using MonitorX.Core.Protocol.Messages;

namespace MonitorX.Core.Tests.Protocol;

public class FrameCodecTests
{
    [Fact]
    public async Task Frame_RoundTrips()
    {
        var ms = new MemoryStream();
        await FrameCodec.WriteAsync(ms, MessageType.CameraFrame, new byte[] { 1, 2, 3, 4 });
        ms.Position = 0;

        var frame = await FrameCodec.ReadAsync(ms);

        Assert.NotNull(frame);
        Assert.Equal(MessageType.CameraFrame, frame!.Value.Type);
        Assert.Equal(new byte[] { 1, 2, 3, 4 }, frame.Value.Payload);
    }

    [Fact]
    public async Task EmptyPayload_RoundTrips()
    {
        var ms = new MemoryStream(FrameCodec.Encode(MessageType.Ping, ReadOnlySpan<byte>.Empty));
        var frame = await FrameCodec.ReadAsync(ms);
        Assert.Equal(MessageType.Ping, frame!.Value.Type);
        Assert.Empty(frame.Value.Payload);
    }

    [Fact]
    public async Task CleanEof_ReturnsNull()
    {
        Assert.Null(await FrameCodec.ReadAsync(new MemoryStream()));
    }

    [Fact]
    public async Task TruncatedFrame_Throws()
    {
        var bytes = FrameCodec.Encode(MessageType.Video, new byte[10]);
        var ms = new MemoryStream(bytes[..8]);
        await Assert.ThrowsAsync<EndOfStreamException>(async () => await FrameCodec.ReadAsync(ms));
    }

    [Fact]
    public async Task HugeLength_IsRejected()
    {
        var bytes = new byte[] { 4, 0x7F, 0xFF, 0xFF, 0xFF };
        await Assert.ThrowsAsync<InvalidDataException>(async () => await FrameCodec.ReadAsync(new MemoryStream(bytes)));
    }

    [Fact]
    public void Length_IsBigEndian()
    {
        var bytes = FrameCodec.Encode(MessageType.Video, new byte[258]);
        Assert.Equal(new byte[] { 4, 0, 0, 1, 2 }, bytes[..5]);
    }

    [Fact]
    public void Json_MessagesUseCamelCase()
    {
        var json = System.Text.Encoding.UTF8.GetString(Json.Serialize(new ConfigMessage(1920, 1080, 60, 8000, true)));
        Assert.Contains("\"bitrateKbps\":8000", json);
        var back = Json.Deserialize<HelloMessage>("""{"device":"d","model":"m","screenWidth":2400,"screenHeight":1080,"density":420,"appVersion":"1","pin":null}"""u8);
        Assert.Equal(2400, back!.ScreenWidth);
    }
}
