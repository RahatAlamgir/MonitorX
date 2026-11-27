using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using MonitorX.App.Infrastructure;
using QRCoder;
using MonitorX.Core.Engine;
using MonitorX.Core.Net;

namespace MonitorX.App.ViewModels;

public sealed class MainViewModel : ViewModelBase
{
    private readonly DispatcherTimer _applyTimer;
    private Core.Settings.StreamSettings? _pending;

    public MonitorXEngine Engine { get; }
    public SettingsViewModel Settings { get; }
    public ObservableCollection<string> LogLines { get; } = new();

    public ICommand DisconnectCommand { get; }
    public ICommand ReconnectUsbCommand { get; }
    public ICommand NewPinCommand { get; }
    public ICommand RefreshMonitorsCommand { get; }
    public ICommand OpenCameraCommand { get; }
    public ICommand OpenFilesCommand { get; }

    public event Action? OpenCameraRequested;
    public event Action? OpenFilesRequested;

    public MainViewModel(MonitorXEngine engine)
    {
        Engine = engine;
        Settings = new SettingsViewModel(engine.Settings);

        // Apply settings shortly after the last change, so dragging a slider doesn't restart video 50 times.
        _applyTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _applyTimer.Tick += (_, _) =>
        {
            _applyTimer.Stop();
            if (_pending != null) { Engine.ApplySettings(_pending); _pending = null; }
        };
        Settings.Changed += s => { _pending = s; _applyTimer.Stop(); _applyTimer.Start(); };

        engine.StateChanged += () => OnUi(RaiseState);
        engine.Log += m => OnUi(() => AddLog(m));

        DisconnectCommand = new RelayCommand(() => _ = Engine.DisconnectAsync(), () => IsConnected);
        ReconnectUsbCommand = new RelayCommand(() => _ = Engine.ReconnectUsbAsync());
        NewPinCommand = new RelayCommand(Engine.NewPairingPin);
        RefreshMonitorsCommand = new RelayCommand(Settings.RefreshMonitors);
        OpenCameraCommand = new RelayCommand(() => OpenCameraRequested?.Invoke(), () => IsConnected);
        OpenFilesCommand = new RelayCommand(() => OpenFilesRequested?.Invoke(), () => IsConnected);
    }

    private string _qrText = "";
    private ImageSource? _qrImage;

    /// <summary>QR code with this PC's addresses, port and pairing code. The phone scans it to connect over Wi-Fi.</summary>
    public ImageSource? QrImage
    {
        get
        {
            string text = PairingLink.Build(NetworkInfoHelper.LocalAddresses(), Engine.Settings.Port, Engine.Settings.PairingPin);
            if (text == _qrText) return _qrImage;
            _qrText = text;
            try
            {
                using var generator = new QRCodeGenerator();
                using var data = generator.CreateQrCode(text, QRCodeGenerator.ECCLevel.M);
                var png = new PngByteQRCode(data).GetGraphic(10);
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.StreamSource = new MemoryStream(png);
                image.EndInit();
                image.Freeze();
                _qrImage = image;
            }
            catch (Exception) { _qrImage = null; }
            return _qrImage;
        }
    }

    public bool IsConnected => Engine.Session != null;
    public string StatusText => Engine.StatusText;
    public string Pin => Engine.Settings.PairingPin;

    public string AddressText
    {
        get
        {
            var ips = NetworkInfoHelper.LocalAddresses();
            return ips.Count == 0 ? "No network found" : string.Join("   ", ips.Select(i => $"{i}:{Engine.Settings.Port}"));
        }
    }

    public string UsbText
    {
        get
        {
            if (Engine.AdbPath == null) return "adb not found – USB auto-connect is off (Wi-Fi still works).";
            var d = Engine.UsbDevices;
            return d.Count == 0 ? "No phone detected. Plug it in with a USB cable and enable USB debugging."
                                : string.Join(", ", d.Select(x => x.ToString()));
        }
    }

    public string StatsText
    {
        get
        {
            var session = Engine.Session;
            var s = Engine.PhoneStats;
            if (session == null || s == null) return "";
            string link = session.IsLoopback ? "USB" : "Wi-Fi";
            return $"{link}, ping {session.RoundTripMs} ms · phone {s.Fps} fps, decode {s.DecodeMs} ms, battery {s.Battery}%, dropped {s.Dropped}";
        }
    }

    public string FfmpegWarning => Engine.FfmpegPath == null
        ? "ffmpeg is missing. Run scripts\\setup-tools.ps1 once so video can start."
        : "";

    private void RaiseState()
    {
        foreach (var n in new[] { nameof(IsConnected), nameof(StatusText), nameof(Pin), nameof(QrImage), nameof(AddressText), nameof(UsbText), nameof(StatsText), nameof(FfmpegWarning) })
            Raise(n);
        CommandManager.InvalidateRequerySuggested();
    }

    private void AddLog(string message)
    {
        LogLines.Add($"{DateTime.Now:HH:mm:ss}  {message}");
        while (LogLines.Count > 200) LogLines.RemoveAt(0);
    }

    private static void OnUi(Action action)
    {
        var d = Application.Current?.Dispatcher;
        if (d == null || d.CheckAccess()) action(); else d.BeginInvoke(action);
    }
}
