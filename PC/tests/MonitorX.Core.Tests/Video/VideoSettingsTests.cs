using MonitorX.Core.Settings;
using MonitorX.Core.Video;

namespace MonitorX.Core.Tests.Video;

public class VideoSettingsTests
{
    [Theory]
    [InlineData(2400, 1080, 1920, 1080, 1920, 864)]
    [InlineData(1080, 2400, 1920, 1080, 1920, 864)] // portrait phone is normalised to landscape
    [InlineData(1920, 1080, 1280, 720, 1280, 720)]
    [InlineData(2560, 1600, 1920, 1080, 1728, 1080)]
    public void Fit_KeepsPhoneAspect(int pw, int ph, int mw, int mh, int ew, int eh)
    {
        Assert.Equal((ew, eh), ResolutionFitter.Fit(pw, ph, mw, mh));
    }

    [Fact]
    public void Fit_NeverUpscales()
    {
        Assert.Equal((800, 600), ResolutionFitter.Fit(800, 600, 1920, 1080));
    }

    [Fact]
    public void PickForPhone_ChoosesMatchingShape()
    {
        (int, int)[] modes = [(800, 600), (1366, 768), (1920, 1080), (2560, 1440), (3840, 2160), (2400, 1080), (1920, 864)];
        Assert.Equal((2400, 1080), DisplayModes.PickForPhone(modes.Select(m => (m.Item1, m.Item2)).ToList(), 2400, 1080));
        // phone smaller than the biggest matching mode → biggest that is not larger than the phone
        Assert.Equal((1920, 864), DisplayModes.PickForPhone(new List<(int, int)> { (1920, 864), (3000, 1350) }, 2400, 1080));
    }

    [Fact]
    public void PickForPhone_NoMatchingShape_PicksClosest()
    {
        var pick = DisplayModes.PickForPhone(new List<(int, int)> { (800, 600), (1920, 1080), (3840, 2160) }, 2400, 1080);
        Assert.Equal((1920, 1080), pick); // 16:9 is closer to 20:9 than 4:3; 3840 is the same shape but bigger than the phone
    }

    [Fact]
    public void Fit_UnknownPhone_UsesBox()
    {
        Assert.Equal((1280, 720), ResolutionFitter.Fit(0, 0, 1280, 720));
    }

    [Fact]
    public void Args_Software_ContainsLowLatencyFlags()
    {
        var mon = new MonitorInfo(1, @"\\.\DISPLAY2", 1920, 0, 1920, 1080, false);
        var args = EncoderArgsBuilder.Build(new EncoderOptions(1280, 720, 60, 8000, mon, CaptureMethod.Gdi, EncoderKind.Software));

        Assert.Contains("-offset_x 1920 -offset_y 0 -video_size 1920x1080", args);
        Assert.Contains("-framerate 60", args);
        Assert.Contains("libx264", args);
        Assert.Contains("zerolatency", args);
        Assert.Contains("-b:v 8000k", args);
        Assert.Contains("scale=1280:720", args);
        Assert.Contains("out_color_matrix=bt709", args);
        Assert.Contains("-colorspace bt709", args);
        Assert.EndsWith("pipe:1", args);
    }

    [Fact]
    public void Args_QuickSync_UsesLowLatencyQueue()
    {
        var mon = new MonitorInfo(0, "d", 0, 0, 1920, 1080, true);
        var args = EncoderArgsBuilder.Build(new EncoderOptions(1920, 1080, 60, 12000, mon, CaptureMethod.DesktopDuplication, EncoderKind.QuickSync));
        Assert.Contains("-async_depth 1", args);
        Assert.Contains("-look_ahead 0", args);
    }

    [Fact]
    public void Args_DesktopDuplication_DownloadsFrames()
    {
        var mon = new MonitorInfo(1, "d", 0, 0, 1920, 1080, false);
        var args = EncoderArgsBuilder.Build(new EncoderOptions(1920, 1080, 30, 4000, mon, CaptureMethod.DesktopDuplication, EncoderKind.Nvenc));
        Assert.Contains("ddagrab=output_idx=1", args);
        Assert.Contains("hwdownload", args);
        Assert.Contains("h264_nvenc", args);
    }

    [Fact]
    public void Candidates_AutoPrefersHardwareThenSoftware()
    {
        var available = new HashSet<EncoderKind> { EncoderKind.Software, EncoderKind.Amf, EncoderKind.Nvenc };
        Assert.Equal([EncoderKind.Nvenc, EncoderKind.Amf, EncoderKind.Software], EncoderProbe.Candidates(EncoderChoice.Auto, available));
        Assert.Equal([EncoderKind.Software], EncoderProbe.Candidates(EncoderChoice.Software, available));
        Assert.Equal([EncoderKind.Software], EncoderProbe.Candidates(EncoderChoice.Intel, available)); // Intel missing → software
    }

    [Fact]
    public void Choose_PrefersSecondMonitorWhenAuto()
    {
        var list = new List<MonitorInfo>
        {
            new(0, "a", 0, 0, 1920, 1080, true),
            new(1, "b", 1920, 0, 1920, 1080, false),
        };
        Assert.Equal(1, MonitorEnumerator.Choose(list, -1)!.Index);
        Assert.Equal(0, MonitorEnumerator.Choose(list, 0)!.Index);
        Assert.Equal(0, MonitorEnumerator.Choose(list.Take(1).ToList(), -1)!.Index);
    }
}
