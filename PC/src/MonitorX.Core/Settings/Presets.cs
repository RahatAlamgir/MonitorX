namespace MonitorX.Core.Settings;

public sealed record ResolutionPreset(string Name, int Width, int Height)
{
    public override string ToString() => Name;
}

/// <summary>Choices offered in the PC settings panel.</summary>
public static class Presets
{
    public static readonly IReadOnlyList<ResolutionPreset> Resolutions =
    [
        new("854 x 480  (battery saver)", 854, 480),
        new("1280 x 720  (HD)", 1280, 720),
        new("1600 x 900", 1600, 900),
        new("1920 x 1080  (Full HD)", 1920, 1080),
        new("2560 x 1440  (QHD)", 2560, 1440),
    ];

    public static readonly IReadOnlyList<int> FpsOptions = [15, 24, 30, 45, 60, 90, 120];

    public static readonly IReadOnlyList<int> BitrateOptionsKbps = [2000, 4000, 6000, 8000, 12000, 16000, 25000, 40000];

    public static readonly IReadOnlyList<int> CameraFpsOptions = [10, 15, 24, 30];

    public static readonly IReadOnlyList<ResolutionPreset> CameraResolutions =
    [
        new("640 x 480", 640, 480),
        new("1280 x 720", 1280, 720),
        new("1920 x 1080", 1920, 1080),
    ];
}
