namespace MonitorX.Core.Input;

public static class TouchMapper
{
    /// <summary>
    /// Maps a normalised touch on the video frame (which may be letterboxed) to pixel offsets
    /// inside the captured monitor. Returns null if the touch landed on the black bars.
    /// </summary>
    public static (int X, int Y)? ToMonitorPixels(float nx, float ny, int monitorW, int monitorH, int frameW, int frameH)
    {
        if (monitorW <= 0 || monitorH <= 0 || frameW <= 0 || frameH <= 0) return null;

        double scale = Math.Min((double)frameW / monitorW, (double)frameH / monitorH);
        double contentW = monitorW * scale, contentH = monitorH * scale;
        double offX = (frameW - contentW) / 2, offY = (frameH - contentH) / 2;

        double px = (nx * frameW - offX) / scale;
        double py = (ny * frameH - offY) / scale;
        if (px < -1 || py < -1 || px > monitorW + 1 || py > monitorH + 1) return null;

        return ((int)Math.Clamp(px, 0, monitorW - 1), (int)Math.Clamp(py, 0, monitorH - 1));
    }
}
