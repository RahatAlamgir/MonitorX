namespace MonitorX.Core.Video;

/// <summary>
/// Splits a raw H.264 Annex-B byte stream into access units (one per picture).
/// A NAL unit is complete once the next start code arrives; a picture is complete once the
/// header of the next picture's first NAL is visible. So output lags by about one frame.
/// Multi-slice pictures are supported: a new picture starts at a slice with first_mb_in_slice == 0.
/// Uses one reusable byte buffer so streaming at high bitrates doesn't churn the garbage collector.
/// </summary>
public sealed class AnnexBParser
{
    private byte[] _buf = new byte[256 * 1024];
    private int _len;
    private readonly List<byte[]> _currentNals = new();
    private bool _currentHasSlice;

    public event Action<EncodedUnit>? UnitReady;

    public void Push(ReadOnlySpan<byte> data)
    {
        if (_len + data.Length > _buf.Length)
            Array.Resize(ref _buf, Math.Max(_buf.Length * 2, _len + data.Length));
        data.CopyTo(_buf.AsSpan(_len));
        _len += data.Length;
        Drain();
    }

    private void RemoveFront(int count)
    {
        if (count <= 0) return;
        Buffer.BlockCopy(_buf, count, _buf, 0, _len - count);
        _len -= count;
    }

    private void Drain()
    {
        while (true)
        {
            int s1 = FindStartCode(0, out int len1);
            if (s1 < 0)
            {
                // No start code yet: keep only the tail in case one is split across pushes.
                if (_len > 3) RemoveFront(_len - 3);
                return;
            }

            int s2 = FindStartCode(s1 + len1, out int len2);
            if (s2 < 0) { RemoveFront(s1); return; } // current NAL still arriving

            int headerAt = s2 + len2;
            if (headerAt + 1 >= _len) { RemoveFront(s1); return; } // need 2 bytes of the next NAL

            byte nextType = (byte)(_buf[headerAt] & 0x1F);
            bool nextFirstSlice = nextType is 1 or 5 && (_buf[headerAt + 1] & 0x80) != 0;

            var nal = _buf.AsSpan(s1 + len1, s2 - (s1 + len1)).ToArray();
            RemoveFront(s2);
            AddNal(nal, nextType, nextFirstSlice);
        }
    }

    private int FindStartCode(int from, out int length)
    {
        for (int i = from; i + 2 < _len; i++)
        {
            if (_buf[i] != 0 || _buf[i + 1] != 0) continue;
            if (_buf[i + 2] == 1) { length = 3; return i; }
            if (_buf[i + 2] == 0 && i + 3 < _len && _buf[i + 3] == 1) { length = 4; return i; }
        }
        length = 0;
        return -1;
    }

    private void AddNal(byte[] nal, byte nextType, bool nextIsFirstSlice)
    {
        if (nal.Length == 0) return;
        int type = nal[0] & 0x1F;
        _currentNals.Add(nal);
        if (type is 1 or 5) _currentHasSlice = true;

        // The next NAL opens a new picture → this one is finished.
        bool nextOpensPicture = nextIsFirstSlice || nextType is 6 or 7 or 8 or 9;
        if (_currentHasSlice && nextOpensPicture) Flush();
    }

    private void Flush()
    {
        if (_currentNals.Count == 0) return;

        bool key = false, config = false;
        int total = 0;
        foreach (var n in _currentNals) total += 4 + n.Length;
        var data = new byte[total];
        int o = 0;
        foreach (var n in _currentNals)
        {
            data[o + 3] = 1; // 00 00 00 01
            o += 4;
            Buffer.BlockCopy(n, 0, data, o, n.Length);
            o += n.Length;
            int t = n[0] & 0x1F;
            if (t == 5) key = true;
            if (t is 7 or 8) config = true;
        }

        _currentNals.Clear();
        _currentHasSlice = false;
        UnitReady?.Invoke(new EncodedUnit(data, key, config));
    }
}
