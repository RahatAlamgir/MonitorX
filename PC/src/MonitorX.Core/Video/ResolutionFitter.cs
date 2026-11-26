namespace MonitorX.Core.Video;

public static class ResolutionFitter
{
    /// <summary>
    /// Largest even-sized rectangle with the phone's aspect ratio that fits inside maxW x maxH.
    /// The phone size is normalised to landscape because MonitorX shows landscape only.
    /// </summary>
    public static (int Width, int Height) Fit(int phoneW, int phoneH, int maxW, int maxH)
    {
        if (phoneW <= 0 || phoneH <= 0) return (Even(maxW), Even(maxH));
        int pw = Math.Max(phoneW, phoneH);
        int ph = Math.Min(phoneW, phoneH);

        // Never enlarge: scaling a small screen up only costs bandwidth and encoder time.
        double scale = Math.Min(1.0, Math.Min((double)maxW / pw, (double)maxH / ph));
        int w = Even((int)Math.Floor(pw * scale));
        int h = Even((int)Math.Floor(ph * scale));
        return (Math.Max(w, 2), Math.Max(h, 2));
    }

    private static int Even(int v) => v & ~1;
}
