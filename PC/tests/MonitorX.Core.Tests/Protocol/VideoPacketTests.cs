using MonitorX.Core.Protocol;

namespace MonitorX.Core.Tests.Protocol;

public class VideoPacketTests
{
    [Fact]
    public void Packet_RoundTrips()
    {
        var packet = VideoPacket.Build(VideoFlags.KeyFrame | VideoFlags.HasConfig, 123456789012L, new byte[] { 9, 8, 7 });

        Assert.True(VideoPacket.TryParse(packet, out var flags, out var pts, out var data));
        Assert.Equal(VideoFlags.KeyFrame | VideoFlags.HasConfig, flags);
        Assert.Equal(123456789012L, pts);
        Assert.Equal(new byte[] { 9, 8, 7 }, data.ToArray());
    }

    [Fact]
    public void TooShort_IsRejected()
    {
        Assert.False(VideoPacket.TryParse(new byte[3], out _, out _, out _));
    }
}
