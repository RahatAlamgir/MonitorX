using MonitorX.Core.Input;
using MonitorX.Core.Net;
using MonitorX.Core.Protocol;
using MonitorX.Core.Protocol.Messages;
using MonitorX.Core.Settings;
using MonitorX.Core.Usb;
using MonitorX.Core.Video;

namespace MonitorX.Core.Engine;

/// <summary>
/// The brain of the PC app. Owns the server, USB watcher, beacon and video pipeline,
/// and reacts to phones connecting and settings changing. The UI only talks to this class.
/// </summary>
public sealed partial class MonitorXEngine : IAsyncDisposable
{
    private readonly SettingsStore _store;
    private readonly SessionServer _server;
    private readonly DiscoveryBeacon _beacon = new();
    private readonly StreamController _stream = new();
    private readonly SemaphoreSlim _streamLock = new(1, 1);
    private UsbAutoConnector? _usb;
    private PhoneSession? _session;
    private MonitorInfo? _activeMonitor;
    private (int W, int H) _frameSize;

    public StreamSettings Settings { get; private set; }
    public PhoneSession? Session => _session;
    public StatsMessage? PhoneStats { get; private set; }
    public IReadOnlyList<UsbDeviceInfo> UsbDevices { get; private set; } = [];
    public string? AdbPath { get; private set; }
    public string? FfmpegPath { get; private set; }
    public string StatusText { get; private set; } = "Starting...";

    public event Action? StateChanged;
    public event Action<string>? Log;
    public event Action<byte[]>? CameraFrameReceived;

    public MonitorXEngine(SettingsStore? store = null)
    {
        _store = store ?? new SettingsStore();
        Settings = _store.Load();
        _server = new SessionServer(() => Settings.PairingPin);
        _server.Log += m => WriteLog(m);
        _server.SessionAccepted += OnSessionAccepted;
        _stream.Log += m => WriteLog(m);
        _stream.Failed += OnStreamFailed;
    }

    private static readonly string LogFile =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MonitorX", "log.txt");

    /// <summary>Every log line also goes to %APPDATA%\MonitorX\log.txt so problems can be diagnosed after the fact.</summary>
    private void WriteLog(string message)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LogFile)!);
            File.AppendAllText(LogFile, $"{DateTime.Now:HH:mm:ss}  {message}{Environment.NewLine}");
        }
        catch (IOException) { /* logging must never break the app */ }
        Log?.Invoke(message);
    }

    public void Start()
    {
        try { File.WriteAllText(LogFile, ""); } catch (Exception) { }
        FfmpegPath = FfmpegLocator.Find();
        if (FfmpegPath == null)
            WriteLog("ffmpeg not found - video will not start. Run scripts\\setup-tools.ps1.");

        _server.Start(Settings.Port);
        _beacon.Start(Environment.MachineName, Settings.Port);
        StartUsbWatcher();
        SetStatus("Waiting for your phone...");
    }

    private void StartUsbWatcher()
    {
        AdbPath = AdbLocator.Find();
        if (AdbPath == null)
        {
            WriteLog("adb not found - USB auto-connect disabled (Wi-Fi still works).");
            return;
        }
        _usb = new UsbAutoConnector(new AdbClient(AdbPath), () => Settings.Port);
        _usb.Log += m => WriteLog(m);
        _usb.DevicesChanged += d => { UsbDevices = d; StateChanged?.Invoke(); };
        if (Settings.AutoUsb) _usb.Start();
    }

    public Task ReconnectUsbAsync() => _usb?.ReconnectAllAsync() ?? Task.CompletedTask;

    public void NewPairingPin()
    {
        Settings.PairingPin = SettingsStore.NewPin();
        _store.Save(Settings);
        StateChanged?.Invoke();
    }

    public async Task DisconnectAsync()
    {
        var s = _session;
        if (s != null) await s.DisposeAsync().ConfigureAwait(false);
    }

    // ---- phone connects / disconnects ----

    private void OnSessionAccepted(PhoneSession session)
    {
        var old = Interlocked.Exchange(ref _session, session);
        if (old != null) _ = old.DisposeAsync();

        PhoneStats = null;
        _adapter = new BitrateAdapter(WifiCapKbps);
        _ = MonitorLinkAsync(session);
        session.CameraFrameReceived += f => CameraFrameReceived?.Invoke(f);
        session.TouchReceived += OnTouch;
        session.StatsReceived += s => { PhoneStats = s; StateChanged?.Invoke(); };
        session.Closed += () => OnSessionClosed(session);

        WriteLog($"{session.RemoteName} connected ({(session.IsLoopback ? "USB" : "Wi-Fi")}).");
        SetStatus($"Connected: {session.RemoteName} via {(session.IsLoopback ? "USB" : "Wi-Fi")}");
        _ = ApplyAsync(restartVideo: true);
    }

    private void OnSessionClosed(PhoneSession session)
    {
        if (!ReferenceEquals(Interlocked.CompareExchange(ref _session, null, session), session)) return;
        _stream.Stop();
        PhoneStats = null;
        WriteLog("Phone disconnected.");
        SetStatus("Waiting for your phone...");
    }

    private void OnStreamFailed(string message)
    {
        WriteLog(message);
        SetStatus(message);
    }

    // ---- link quality (Wi-Fi) ----

    private BitrateAdapter? _adapter;

    /// <summary>Highest bitrate allowed over Wi-Fi: the Wi-Fi limit, but never above the main quality setting.</summary>
    private int WifiCapKbps => Math.Min(Settings.BitrateKbps, Settings.WifiBitrateKbps);

    /// <summary>Bitrate actually in use: the chosen one, lowered while a Wi-Fi link is struggling.</summary>
    public int EffectiveBitrateKbps => _session is { IsLoopback: false } && _adapter != null ? _adapter.CurrentKbps : Settings.BitrateKbps;

    /// <summary>Every 3 s: measure the round-trip time and, on Wi-Fi, lower or restore the video bitrate to match the link.</summary>
    private async Task MonitorLinkAsync(PhoneSession session)
    {
        long lastDropped = 0;
        while (ReferenceEquals(_session, session))
        {
            session.SendPing();
            await Task.Delay(3000).ConfigureAwait(false);
            if (!ReferenceEquals(_session, session)) return;

            long dropped = session.DroppedVideoFrames;
            long delta = dropped - lastDropped;
            lastDropped = dropped;
            StateChanged?.Invoke();

            if (session.IsLoopback || _adapter == null || !Settings.StreamEnabled) continue; // USB is fast enough
            if (_adapter.Update(delta, session.RoundTripMs) is { } kbps)
            {
                WriteLog($"Wi-Fi link {(delta >= BitrateAdapter.DropsToReduce || session.RoundTripMs > BitrateAdapter.SlowRttMs ? "struggling" : "stable")} (ping {session.RoundTripMs} ms, {delta} dropped): video now {kbps / 1000.0:0.#} Mbps.");
                await ApplyAsync(restartVideo: true).ConfigureAwait(false);
            }
        }
    }

    // ---- settings ----

    public void ApplySettings(StreamSettings updated)
    {
        var old = Settings;
        Settings = updated;
        _store.Save(updated);
        if (old.BitrateKbps != updated.BitrateKbps || old.WifiBitrateKbps != updated.WifiBitrateKbps)
            _adapter?.SetConfigured(WifiCapKbps);

        if (updated.AutoUsb != old.AutoUsb)
        {
            if (updated.AutoUsb) _usb?.Start(); else _usb?.Stop();
        }
        _ = ApplyAsync(restartVideo: old.RequiresEncoderRestart(updated) || old.StreamEnabled != updated.StreamEnabled);
    }

    private async Task ApplyAsync(bool restartVideo)
    {
        var session = _session;
        if (session == null) return;
        SendCameraControl(session);

        await _streamLock.WaitAsync().ConfigureAwait(false);
        try
        {
            if (!ReferenceEquals(session, _session)) return;
            if (!Settings.StreamEnabled)
            {
                _stream.Stop();
                session.SendJson(MessageType.Config, new ConfigMessage(0, 0, Settings.Fps, Settings.BitrateKbps, false));
                SetStatus($"Connected: {session.RemoteName} - display OFF");
                return;
            }
            if (restartVideo || !_stream.IsRunning) await StartVideoAsync(session).ConfigureAwait(false);
        }
        finally { _streamLock.Release(); }
    }

    private async Task StartVideoAsync(PhoneSession session)
    {
        var monitors = MonitorEnumerator.GetAll();
        var monitor = MonitorEnumerator.Choose(monitors, Settings.MonitorIndex);
        if (monitor == null) { OnStreamFailed("No monitor found."); return; }

        // Automatic choice with several extra screens: use the one that can be shaped most like the phone.
        if (Settings.MonitorIndex < 0 && Settings.AutoResolution)
        {
            double phoneAspect = (double)Math.Max(session.Hello.ScreenWidth, session.Hello.ScreenHeight) /
                                 Math.Max(1, Math.Min(session.Hello.ScreenWidth, session.Hello.ScreenHeight));
            var best = monitors.Where(m => !m.IsPrimary)
                .Select(m => (Monitor: m, Mode: DisplayModes.PickForPhone(DisplayModes.List(m.DeviceName), session.Hello.ScreenWidth, session.Hello.ScreenHeight)))
                .Where(x => x.Mode != null)
                .OrderBy(x => Math.Abs((double)Math.Max(x.Mode!.Value.W, x.Mode.Value.H) / Math.Min(x.Mode.Value.W, x.Mode.Value.H) - phoneAspect))
                .FirstOrDefault();
            if (best.Monitor != null) monitor = best.Monitor;
        }

        // A virtual (non-main) screen is reshaped to match the phone, so the phone is filled edge to edge.
        if (Settings.AutoResolution && !monitor.IsPrimary)
        {
            var wanted = DisplayModes.PickForPhone(DisplayModes.List(monitor.DeviceName), session.Hello.ScreenWidth, session.Hello.ScreenHeight);
            if (wanted is { } m && (m.W != monitor.Width || m.H != monitor.Height))
            {
                if (DisplayModes.TrySet(monitor.DeviceName, m.W, m.H))
                {
                    WriteLog($"Set {monitor.DeviceName} to {m.W}x{m.H} to match the phone.");
                    await Task.Delay(800).ConfigureAwait(false); // let Windows apply the new mode
                    monitor = MonitorEnumerator.GetAll().FirstOrDefault(x => x.DeviceName == monitor.DeviceName) ?? monitor;
                }
                else WriteLog($"Could not change {monitor.DeviceName} to {m.W}x{m.H}.");
            }
            else if (wanted == null) WriteLog("Virtual screen has no modes to choose from.");
        }

        // Frame = the screen's own shape, scaled to fit the chosen size. (Fixed size when "match" is off.)
        var (w, h) = Settings.AutoResolution
            ? ResolutionFitter.Fit(monitor.Width, monitor.Height, Settings.Width, Settings.Height)
            : (Settings.Width & ~1, Settings.Height & ~1);

        _activeMonitor = monitor;
        _frameSize = (w, h);
        int kbps = EffectiveBitrateKbps;
        session.SendJson(MessageType.Config, new ConfigMessage(w, h, Settings.Fps, kbps, true));

        var effective = Settings.Clone();
        effective.BitrateKbps = kbps;
        bool ok = await _stream.StartAsync(session, effective, monitor, w, h).ConfigureAwait(false);
        if (ok) SetStatus($"Streaming {monitor} -> {session.RemoteName} at {w}x{h} {Settings.Fps}fps, {kbps / 1000.0:0.#} Mbps");
    }

    private static void SendCameraControlCore(PhoneSession s, StreamSettings c) =>
        s.SendJson(MessageType.CameraControl,
            new CameraControl(c.CameraEnabled, c.CameraFacing, c.CameraWidth, c.CameraHeight, c.CameraFps, c.CameraQuality));

    private void SendCameraControl(PhoneSession s) => SendCameraControlCore(s, Settings);

    // ---- touch ----

    private void OnTouch(TouchMessage t)
    {
        var monitor = _activeMonitor;
        if (!Settings.TouchInput || monitor == null || !Settings.StreamEnabled) return;
        var p = TouchMapper.ToMonitorPixels(t.X, t.Y, monitor.Width, monitor.Height, _frameSize.W, _frameSize.H);
        if (p == null) return;
        MouseInjector.Apply(t.Action, monitor.X + p.Value.X, monitor.Y + p.Value.Y);
    }

    private void SetStatus(string text)
    {
        StatusText = text;
        StateChanged?.Invoke();
    }

    public async ValueTask DisposeAsync()
    {
        _beacon.Dispose();
        _usb?.Dispose();
        _server.Dispose();
        _stream.Dispose();
        var s = _session;
        if (s != null) await s.DisposeAsync().ConfigureAwait(false);
    }
}
