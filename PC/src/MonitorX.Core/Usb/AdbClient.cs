using System.Diagnostics;

namespace MonitorX.Core.Usb;

/// <summary>Thin wrapper that runs adb commands and returns their output.</summary>
public sealed class AdbClient
{
    private readonly string _adbPath;

    public AdbClient(string adbPath) => _adbPath = adbPath;

    public async Task<(int ExitCode, string Output)> RunAsync(string arguments, int timeoutMs = 15000, CancellationToken ct = default)
    {
        var psi = new ProcessStartInfo(_adbPath, arguments)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        using var p = Process.Start(psi) ?? throw new InvalidOperationException("Could not start adb.");
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeoutMs);
        try
        {
            var stdout = p.StandardOutput.ReadToEndAsync(cts.Token);
            var stderr = p.StandardError.ReadToEndAsync(cts.Token);
            await p.WaitForExitAsync(cts.Token).ConfigureAwait(false);
            return (p.ExitCode, (await stdout.ConfigureAwait(false)) + (await stderr.ConfigureAwait(false)));
        }
        catch (OperationCanceledException)
        {
            try { p.Kill(true); } catch (InvalidOperationException) { }
            return (-1, "adb timed out.");
        }
    }

    public async Task<List<UsbDeviceInfo>> ListDevicesAsync(CancellationToken ct = default)
    {
        var (_, output) = await RunAsync("devices -l", 15000, ct).ConfigureAwait(false);
        return AdbParser.ParseDevices(output);
    }
}
