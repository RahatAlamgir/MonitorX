namespace MonitorX.Core.Usb;

/// <summary>Finds adb.exe (Android platform-tools).</summary>
public static class AdbLocator
{
    public static string? Find()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var candidates = new List<string>
        {
            Path.Combine(AppContext.BaseDirectory, "adb.exe"),
            Path.Combine(AppContext.BaseDirectory, "tools", "adb.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MonitorX", "tools", "adb.exe"),
            Path.Combine(local, "Android", "Sdk", "platform-tools", "adb.exe"),
        };
        foreach (var env in new[] { "ANDROID_HOME", "ANDROID_SDK_ROOT" })
        {
            var root = Environment.GetEnvironmentVariable(env);
            if (!string.IsNullOrEmpty(root)) candidates.Add(Path.Combine(root, "platform-tools", "adb.exe"));
        }
        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
        {
            try { candidates.Add(Path.Combine(dir.Trim('"'), "adb.exe")); }
            catch (ArgumentException) { }
        }
        return candidates.FirstOrDefault(File.Exists);
    }

    /// <summary>Finds the phone app's APK so it can be installed automatically.</summary>
    public static string? FindApk()
    {
        var b = AppContext.BaseDirectory;
        string[] candidates =
        [
            Path.Combine(b, "MonitorX.apk"),
            Path.Combine(b, "apk", "MonitorX.apk"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MonitorX", "MonitorX.apk"),
            Path.Combine(b, "..", "..", "..", "..", "..", "..", "dist", "MonitorX.apk"),
            Path.Combine(b, "..", "..", "..", "..", "..", "..", "Mobile", "app", "build", "outputs", "apk", "debug", "app-debug.apk"),
        ];
        var hit = candidates.FirstOrDefault(File.Exists);
        return hit == null ? null : Path.GetFullPath(hit);
    }
}
