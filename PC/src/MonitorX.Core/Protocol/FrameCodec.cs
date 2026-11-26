using System.Buffers.Binary;

namespace MonitorX.Core.Protocol;

/// <summary>Reads and writes length-prefixed frames: [type:1][length:4 BE][payload].</summary>
public static class FrameCodec
{
    public const int HeaderSize = 5;
    public const int MaxPayload = 32 * 1024 * 1024;

    public static byte[] Encode(MessageType type, ReadOnlySpan<byte> payload)
    {
        if (payload.Length > MaxPayload) throw new InvalidDataException("Payload too large.");
        var buffer = new byte[HeaderSize + payload.Length];
        buffer[0] = (byte)type;
        BinaryPrimitives.WriteInt32BigEndian(buffer.AsSpan(1, 4), payload.Length);
        payload.CopyTo(buffer.AsSpan(HeaderSize));
        return buffer;
    }

    public static async ValueTask WriteAsync(Stream stream, MessageType type, ReadOnlyMemory<byte> payload, CancellationToken ct = default)
    {
        // One write per frame so TCP never sends a header on its own.
        var buffer = Encode(type, payload.Span);
        await stream.WriteAsync(buffer, ct).ConfigureAwait(false);
        await stream.FlushAsync(ct).ConfigureAwait(false);
    }

    /// <summary>Returns null on a clean end of stream (before any header byte).</summary>
    public static async ValueTask<Frame?> ReadAsync(Stream stream, CancellationToken ct = default)
    {
        var header = new byte[HeaderSize];
        if (!await ReadExactAsync(stream, header, allowEofAtStart: true, ct).ConfigureAwait(false)) return null;

        int length = BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(1, 4));
        if (length < 0 || length > MaxPayload) throw new InvalidDataException($"Bad frame length {length}.");

        var payload = length == 0 ? Array.Empty<byte>() : new byte[length];
        if (length > 0) await ReadExactAsync(stream, payload, allowEofAtStart: false, ct).ConfigureAwait(false);
        return new Frame((MessageType)header[0], payload);
    }

    private static async ValueTask<bool> ReadExactAsync(Stream stream, byte[] buffer, bool allowEofAtStart, CancellationToken ct)
    {
        int read = 0;
        while (read < buffer.Length)
        {
            int n = await stream.ReadAsync(buffer.AsMemory(read), ct).ConfigureAwait(false);
            if (n == 0)
            {
                if (read == 0 && allowEofAtStart) return false;
                throw new EndOfStreamException();
            }
            read += n;
        }
        return true;
    }
}
