namespace MonitorX.Core.Video;

/// <summary>Finds ffmpeg.exe: next to the app, in a tools folder, or on PATH.</summary>
public static class FfmpegLocator
{
    public static string? Find()
    {
        var baseDir = AppContext.BaseDirectory;
        string[] candidates =
        [
            Path.Combine(baseDir, "ffmpeg.exe"),
            Path.Combine(baseDir, "tools", "ffmpeg.exe"),
            Path.Combine(baseDir, "..", "..", "..", "..", "..", "..", "tools", "ffmpeg.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MonitorX", "tools", "ffmpeg.exe"),
        ];
        foreach (var c in candidates)
            if (File.Exists(c)) return Path.GetFullPath(c);

        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
        {
            try
            {
                var p = Path.Combine(dir.Trim('"'), "ffmpeg.exe");
                if (File.Exists(p)) return p;
            }
            catch (ArgumentException) { /* bad PATH entry */ }
        }
        return null;
    }
}
