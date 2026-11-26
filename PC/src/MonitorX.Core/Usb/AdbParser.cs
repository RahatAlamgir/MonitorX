namespace MonitorX.Core.Usb;

public static class AdbParser
{
    /// <summary>Parses the output of <c>adb devices -l</c>.</summary>
    public static List<UsbDeviceInfo> ParseDevices(string output)
    {
        var result = new List<UsbDeviceInfo>();
        foreach (var raw in output.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("List of devices") || line.StartsWith('*')) continue;

            var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2) continue;

            string model = "";
            foreach (var p in parts.Skip(2))
                if (p.StartsWith("model:")) model = p["model:".Length..].Replace('_', ' ');
            result.Add(new UsbDeviceInfo(parts[0], parts[1], model));
        }
        return result;
    }
}
