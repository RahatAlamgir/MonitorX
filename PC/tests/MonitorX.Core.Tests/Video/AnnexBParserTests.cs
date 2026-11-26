using MonitorX.Core.Video;

namespace MonitorX.Core.Tests.Video;

public class AnnexBParserTests
{
    private static readonly byte[] Start = [0, 0, 0, 1];

    private static byte[] Nal(byte header, byte second, int extra = 3) =>
        Start.Concat([header, second]).Concat(Enumerable.Repeat((byte)0x55, extra)).ToArray();

    // NAL header bytes: 0x67 SPS, 0x68 PPS, 0x65 IDR slice, 0x41 non-IDR slice.
    // Second byte 0x88 = first_mb_in_slice 0 (first bit 1); 0x08 = a later slice of the same picture.
    private static List<EncodedUnit> Run(byte[] stream, int chunk)
    {
        var units = new List<EncodedUnit>();
        var parser = new AnnexBParser();
        parser.UnitReady += units.Add;
        for (int i = 0; i < stream.Length; i += chunk)
            parser.Push(stream.AsSpan(i, Math.Min(chunk, stream.Length - i)));
        return units;
    }

    [Theory]
    [InlineData(1000)]
    [InlineData(1)]
    [InlineData(7)]
    public void SplitsPicturesAndFlagsKeyframes(int chunk)
    {
        var stream = Nal(0x67, 0x42).Concat(Nal(0x68, 0xCE)).Concat(Nal(0x65, 0x88))   // keyframe unit
            .Concat(Nal(0x41, 0x88)).Concat(Nal(0x41, 0x88))                          // two delta pictures
            .Concat(Start).Concat(new byte[] { 0x09, 0x10 })                          // trailing start of next unit pushes the last one out
            .ToArray();

        var units = Run(stream, chunk);

        Assert.Equal(3, units.Count);
        Assert.True(units[0].IsKeyFrame);
        Assert.True(units[0].HasConfig);
        Assert.False(units[1].IsKeyFrame);
        Assert.False(units[2].HasConfig);
    }

    [Fact]
    public void MultiSlicePicture_StaysOneUnit()
    {
        var stream = Nal(0x41, 0x88).Concat(Nal(0x41, 0x08)).Concat(Nal(0x41, 0x08))   // 3 slices, one picture
            .Concat(Nal(0x41, 0x88)).Concat(Nal(0x41, 0x88))                           // 2 more pictures
            .ToArray();

        var units = Run(stream, 5);

        Assert.Equal(2, units.Count); // pictures 1 and 2 are flushed; picture 3 waits for whatever follows it
        int startCodes = 0;
        for (int i = 0; i + 3 < units[0].Data.Length; i++)
            if (units[0].Data[i] == 0 && units[0].Data[i + 1] == 0 && units[0].Data[i + 2] == 0 && units[0].Data[i + 3] == 1) startCodes++;
        Assert.Equal(3, startCodes);
    }

    [Fact]
    public void UnitData_UsesFourByteStartCodes()
    {
        var stream = Nal(0x41, 0x88).Concat(Nal(0x41, 0x88)).ToArray();
        var units = Run(stream, 100);
        Assert.Single(units);
        Assert.Equal(new byte[] { 0, 0, 0, 1, 0x41 }, units[0].Data[..5]);
    }
}
