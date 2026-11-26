using System.Diagnostics;
using MonitorX.Core.Settings;

namespace MonitorX.Core.Video;

/// <summary>Asks ffmpeg which H.264 encoders it has and orders them by the user's choice.</summary>
public static class EncoderProbe
{
    public static async Task<HashSet<EncoderKind>> AvailableAsync(string ffmpegPath, CancellationToken ct = default)
    {
        var result = new HashSet<EncoderKind> { EncoderKind.Software };
        var psi = new ProcessStartInfo(ffmpegPath, "-hide_banner -encoders")
        {
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        using var p = Process.Start(psi);
        if (p == null) return result;
        string text = await p.StandardOutput.ReadToEndAsync(ct).ConfigureAwait(false);
        await p.WaitForExitAsync(ct).ConfigureAwait(false);

        if (text.Contains("h264_nvenc")) result.Add(EncoderKind.Nvenc);
        if (text.Contains("h264_qsv")) result.Add(EncoderKind.QuickSync);
        if (text.Contains("h264_amf")) result.Add(EncoderKind.Amf);
        return result;
    }

    /// <summary>Order in which encoders are tried. Hardware first, software as the last resort.</summary>
    public static List<EncoderKind> Candidates(EncoderChoice choice, ISet<EncoderKind> available)
    {
        EncoderKind[] order = choice switch
        {
            EncoderChoice.Nvidia => [EncoderKind.Nvenc, EncoderKind.Software],
            EncoderChoice.Intel => [EncoderKind.QuickSync, EncoderKind.Software],
            EncoderChoice.Amd => [EncoderKind.Amf, EncoderKind.Software],
            EncoderChoice.Software => [EncoderKind.Software],
            _ => [EncoderKind.Nvenc, EncoderKind.QuickSync, EncoderKind.Amf, EncoderKind.Software],
        };
        return order.Where(available.Contains).ToList();
    }
}
