using System.Buffers.Binary;

namespace MonitorX.Core.Protocol;

[Flags]
public enum VideoFlags : byte
{
    None = 0,
    KeyFrame = 1,
    HasConfig = 2,
}

/// <summary>Video payload layout: [flags:1][ptsUs:8 BE][H.264 Annex-B access unit].</summary>
public static class VideoPacket
{
    public const int HeaderSize = 9;

    public static byte[] Build(VideoFlags flags, long ptsUs, ReadOnlySpan<byte> data)
    {
        var buffer = new byte[HeaderSize + data.Length];
        buffer[0] = (byte)flags;
        BinaryPrimitives.WriteInt64BigEndian(buffer.AsSpan(1, 8), ptsUs);
        data.CopyTo(buffer.AsSpan(HeaderSize));
        return buffer;
    }

    public static bool TryParse(ReadOnlySpan<byte> payload, out VideoFlags flags, out long ptsUs, out ReadOnlySpan<byte> data)
    {
        if (payload.Length < HeaderSize)
        {
            flags = VideoFlags.None; ptsUs = 0; data = default;
            return false;
        }
        flags = (VideoFlags)payload[0];
        ptsUs = BinaryPrimitives.ReadInt64BigEndian(payload.Slice(1, 8));
        data = payload[HeaderSize..];
        return true;
    }
}
