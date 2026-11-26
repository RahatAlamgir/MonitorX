namespace MonitorX.Core.Video;

/// <summary>One Windows display, in virtual-desktop coordinates.</summary>
public sealed record MonitorInfo(int Index, string DeviceName, int X, int Y, int Width, int Height, bool IsPrimary)
{
    public override string ToString() =>
        $"Monitor {Index + 1}: {Width}x{Height}{(IsPrimary ? " (main)" : "")}";
}
