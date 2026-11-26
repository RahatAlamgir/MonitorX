namespace MonitorX.Core.Usb;

/// <summary>
/// Watches for phones plugged in over USB. For each new one it sets up the port tunnel
/// (adb reverse), installs the phone app if needed, and launches it, so the phone becomes
/// a monitor with no manual steps.
/// </summary>
public sealed class UsbAutoConnector : IDisposable
{
    public const string PackageName = "com.monitorx.phone";
    public const string LaunchActivity = "com.monitorx.phone/.ui.MainActivity";

    private readonly AdbClient _adb;
    private readonly Func<int> _port;
    private readonly HashSet<string> _prepared = new();
    private readonly HashSet<string> _warned = new();
    private CancellationTokenSource? _cts;
    private IReadOnlyList<UsbDeviceInfo> _last = [];

    public event Action<IReadOnlyList<UsbDeviceInfo>>? DevicesChanged;
    public event Action<string>? Log;

    public UsbAutoConnector(AdbClient adb, Func<int> port)
    {
        _adb = adb;
        _port = port;
    }

    public void Start()
    {
        Stop();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        _ = Task.Run(async () =>
        {
            while (!ct.IsCancellationRequested)
            {
                try { await PollOnce(ct).ConfigureAwait(false); }
                catch (OperationCanceledException) { return; }
                catch (Exception ex) { Log?.Invoke($"USB check failed: {ex.Message}"); }
                try { await Task.Delay(1500, ct).ConfigureAwait(false); }
                catch (OperationCanceledException) { return; }
            }
        }, ct);
    }

    private async Task PollOnce(CancellationToken ct)
    {
        var devices = await _adb.ListDevicesAsync(ct).ConfigureAwait(false);

        if (!devices.SequenceEqual(_last))
        {
            _last = devices;
            DevicesChanged?.Invoke(devices);
        }

        _prepared.RemoveWhere(s => devices.All(d => d.Serial != s || !d.IsReady)); // unplugged → forget
        _warned.RemoveWhere(s => devices.All(d => d.Serial != s || d.IsReady));
        foreach (var d in devices)
        {
            if (d.State == "unauthorized" && _warned.Add(d.Serial))
                Log?.Invoke("Phone found. Tap “Allow USB debugging” on the phone screen.");
            if (d.IsReady && _prepared.Add(d.Serial))
                await PrepareAsync(d, ct).ConfigureAwait(false);
        }
    }

    /// <summary>Sets up the tunnel, installs the app if missing, and opens it on the phone.</summary>
    public async Task PrepareAsync(UsbDeviceInfo device, CancellationToken ct = default)
    {
        string s = device.Serial;
        int port = _port();
        Log?.Invoke($"Setting up {device}…");

        var (code, text) = await _adb.RunAsync($"-s {s} reverse tcp:{port} tcp:{port}", ct: ct).ConfigureAwait(false);
        if (code != 0) { Log?.Invoke($"USB tunnel failed: {text.Trim()}"); return; }

        var (_, packages) = await _adb.RunAsync($"-s {s} shell pm list packages {PackageName}", ct: ct).ConfigureAwait(false);
        if (!packages.Contains($"package:{PackageName}"))
        {
            var apk = AdbLocator.FindApk();
            if (apk == null)
                Log?.Invoke("MonitorX is not installed on the phone and no MonitorX.apk was found. See README → Install the phone app.");
            else
            {
                Log?.Invoke("Installing MonitorX on the phone…");
                var (ic, io) = await _adb.RunAsync($"-s {s} install -r -g \"{apk}\"", 120000, ct).ConfigureAwait(false);
                if (ic != 0) { Log?.Invoke($"Install failed: {io.Trim()}"); return; }
            }
        }

        await _adb.RunAsync($"-s {s} shell am start -n {LaunchActivity} --ez usb true --ei port {port}", ct: ct).ConfigureAwait(false);
        Log?.Invoke("Phone app opened. Connecting over USB…");
    }

    /// <summary>Forces a fresh setup of every ready phone (used by the “Reconnect USB” button).</summary>
    public async Task ReconnectAllAsync(CancellationToken ct = default)
    {
        foreach (var d in _last.Where(d => d.IsReady))
            await PrepareAsync(d, ct).ConfigureAwait(false);
    }

    public void Stop()
    {
        try { _cts?.Cancel(); } catch (ObjectDisposedException) { }
    }

    public void Dispose() { Stop(); _cts?.Dispose(); }
}
