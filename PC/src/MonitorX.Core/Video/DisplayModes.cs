using System.Runtime.InteropServices;

namespace MonitorX.Core.Video;

/// <summary>Lists and changes the resolution of a Windows display (used to shape the virtual screen like the phone).</summary>
public static class DisplayModes
{
    public static List<(int W, int H)> List(string deviceName)
    {
        var set = new HashSet<(int, int)>();
        if (!OperatingSystem.IsWindows()) return [];
        var dm = NewDevMode();
        for (int i = 0; EnumDisplaySettings(deviceName, i, ref dm); i++)
            set.Add((dm.dmPelsWidth, dm.dmPelsHeight));
        return set.OrderBy(m => m.Item1 * m.Item2).ToList();
    }

    /// <summary>
    /// Picks the mode whose shape best matches the phone. Among modes with (almost) the same shape it takes the
    /// biggest one that is not larger than the phone's own screen, so nothing is wasted.
    /// </summary>
    public static (int W, int H)? PickForPhone(IReadOnlyList<(int W, int H)> modes, int phoneW, int phoneH)
    {
        if (modes.Count == 0 || phoneW <= 0 || phoneH <= 0) return null;
        double phoneAspect = (double)Math.Max(phoneW, phoneH) / Math.Min(phoneW, phoneH);
        double Diff((int W, int H) m) => Math.Abs((double)Math.Max(m.W, m.H) / Math.Min(m.W, m.H) - phoneAspect);

        // Modes whose shape is as close to the phone's as this screen can offer.
        double best = modes.Min(Diff);
        var close = modes.Where(m => Diff(m) <= best + 0.03).ToList();
        var fitting = close.Where(m => Math.Max(m.W, m.H) <= Math.Max(phoneW, phoneH)).ToList();
        return fitting.Count > 0
            ? fitting.OrderByDescending(m => m.W * m.H).First()
            : close.OrderBy(m => m.W * m.H).First();
    }

    public static bool TrySet(string deviceName, int width, int height)
    {
        if (!OperatingSystem.IsWindows()) return false;
        var dm = NewDevMode();
        if (!EnumDisplaySettings(deviceName, EnumCurrentSettings, ref dm)) return false;
        if (dm.dmPelsWidth == width && dm.dmPelsHeight == height) return true;
        dm.dmPelsWidth = width;
        dm.dmPelsHeight = height;
        dm.dmFields = DmPelsWidth | DmPelsHeight;
        return ChangeDisplaySettingsEx(deviceName, ref dm, IntPtr.Zero, CdsUpdateRegistry, IntPtr.Zero) == 0;
    }

    private const int EnumCurrentSettings = -1;
    private const int DmPelsWidth = 0x80000;
    private const int DmPelsHeight = 0x100000;
    private const int CdsUpdateRegistry = 1;

    private static DevMode NewDevMode() => new() { dmDeviceName = "", dmFormName = "", dmSize = (short)Marshal.SizeOf<DevMode>() };

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    private struct DevMode
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
        public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
        public int dmFields;
        public int dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
        public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
        public short dmLogPixels;
        public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
        public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
    }

    [DllImport("user32.dll", CharSet = CharSet.Ansi)]
    private static extern bool EnumDisplaySettings(string deviceName, int modeNum, ref DevMode devMode);

    [DllImport("user32.dll", CharSet = CharSet.Ansi)]
    private static extern int ChangeDisplaySettingsEx(string deviceName, ref DevMode devMode, IntPtr hwnd, int flags, IntPtr lParam);
}
