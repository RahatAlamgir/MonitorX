using System.Runtime.InteropServices;

namespace MonitorX.Core.Video;

/// <summary>Lists the Windows displays (real or virtual) via EnumDisplayMonitors.</summary>
public static class MonitorEnumerator
{
    public static IReadOnlyList<MonitorInfo> GetAll()
    {
        var list = new List<MonitorInfo>();
        if (!OperatingSystem.IsWindows()) return list;

        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hMon, IntPtr _, ref Rect _, IntPtr _) =>
        {
            var info = new MonitorInfoEx { Size = Marshal.SizeOf<MonitorInfoEx>() };
            if (GetMonitorInfo(hMon, ref info))
            {
                var r = info.Monitor;
                list.Add(new MonitorInfo(list.Count, info.DeviceName, r.Left, r.Top,
                    r.Right - r.Left, r.Bottom - r.Top, (info.Flags & 1) != 0));
            }
            return true;
        }, IntPtr.Zero);
        return list;
    }

    /// <summary>Picks the monitor to capture: the chosen index, otherwise the first non-primary, otherwise the primary.</summary>
    public static MonitorInfo? Choose(IReadOnlyList<MonitorInfo> all, int index)
    {
        if (all.Count == 0) return null;
        if (index >= 0 && index < all.Count) return all[index];
        return all.FirstOrDefault(m => !m.IsPrimary) ?? all.FirstOrDefault(m => m.IsPrimary) ?? all[0];
    }

    private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdc, ref Rect rect, IntPtr data);

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfoEx
    {
        public int Size;
        public Rect Monitor;
        public Rect Work;
        public int Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
    }

    [DllImport("user32.dll")]
    private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc proc, IntPtr data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MonitorInfoEx info);
}
