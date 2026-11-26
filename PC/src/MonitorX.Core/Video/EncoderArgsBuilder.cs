using System.Globalization;
using MonitorX.Core.Settings;

namespace MonitorX.Core.Video;

/// <summary>Builds the ffmpeg command line: screen capture → scale/letterbox → low-latency H.264 → stdout.</summary>
public static class EncoderArgsBuilder
{
    public static string EncoderName(EncoderKind kind) => kind switch
    {
        EncoderKind.Nvenc => "h264_nvenc",
        EncoderKind.QuickSync => "h264_qsv",
        EncoderKind.Amf => "h264_amf",
        _ => "libx264",
    };

    public static string Build(EncoderOptions o)
    {
        var inv = CultureInfo.InvariantCulture;
        int gop = Math.Max(o.Fps, 1); // one keyframe per second: fast recovery after a dropped frame
        int kbps = o.BitrateKbps;

        string input = o.Capture == CaptureMethod.DesktopDuplication
            ? $"-f lavfi -i ddagrab=output_idx={o.Monitor.Index}:framerate={o.Fps}:draw_mouse=1"
            : string.Create(inv,
                $"-f gdigrab -framerate {o.Fps} -draw_mouse 1 -offset_x {o.Monitor.X} -offset_y {o.Monitor.Y} -video_size {o.Monitor.Width}x{o.Monitor.Height} -i desktop");

        string download = o.Capture == CaptureMethod.DesktopDuplication ? "hwdownload,format=bgra," : "";
        string pixFmt = o.Kind == EncoderKind.Software ? "yuv420p" : "nv12";

        // Colour: convert RGB→YUV with the BT.709 matrix in "TV" range and label the stream the same way,
        // otherwise the phone guesses a different standard and colours look washed out or shifted.
        string filter =
            $"{download}scale={o.Width}:{o.Height}:force_original_aspect_ratio=decrease:flags=fast_bilinear," +
            $"pad={o.Width}:{o.Height}:(ow-iw)/2:(oh-ih)/2:black," +
            $"scale=out_color_matrix=bt709:out_range=tv:flags=fast_bilinear,format={pixFmt}," +
            "setparams=colorspace=bt709:color_primaries=bt709:color_trc=bt709:range=tv";

        string codec = o.Kind switch
        {
            EncoderKind.Nvenc =>
                $"-c:v h264_nvenc -preset p1 -tune ll -rc cbr -b:v {kbps}k -maxrate {kbps}k -bufsize {kbps / 2}k -bf 0 -g {gop} -profile:v high -zerolatency 1 -forced-idr 1",
            // async_depth 1: the Intel encoder otherwise keeps ~4 frames in flight, which is pure delay.
            EncoderKind.QuickSync =>
                $"-c:v h264_qsv -preset medium -profile:v high -async_depth 1 -look_ahead 0 -b:v {kbps}k -maxrate {kbps}k -bf 0 -g {gop}",
            EncoderKind.Amf =>
                $"-c:v h264_amf -usage ultralowlatency -quality balanced -profile:v high -rc cbr -b:v {kbps}k -bf 0 -g {gop}",
            _ =>
                $"-c:v libx264 -preset ultrafast -tune zerolatency -b:v {kbps}k -maxrate {kbps}k -bufsize {kbps / 2}k -bf 0 -g {gop} -profile:v high",
        };

        // (Only whole numbers are formatted here, so the current culture can't change the output.)
        return $"-hide_banner -loglevel error -fflags nobuffer {input} -vf \"{filter}\" {codec} " +
               "-colorspace bt709 -color_primaries bt709 -color_trc bt709 -color_range tv " +
               "-bsf:v dump_extra=freq=keyframe -flush_packets 1 -an -f h264 pipe:1";
    }
}
