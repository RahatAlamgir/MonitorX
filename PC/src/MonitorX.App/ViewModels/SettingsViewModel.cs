using System.Collections.ObjectModel;
using MonitorX.App.Infrastructure;
using MonitorX.Core.Settings;
using MonitorX.Core.Video;

namespace MonitorX.App.ViewModels;

public sealed record MonitorChoice(int Index, string Label)
{
    public override string ToString() => Label;
}

/// <summary>Editable view of <see cref="StreamSettings"/>. Any change raises <see cref="Changed"/>.</summary>
public sealed class SettingsViewModel : ViewModelBase
{
    private StreamSettings _s;

    public event Action<StreamSettings>? Changed;

    public IReadOnlyList<ResolutionPreset> Resolutions => Presets.Resolutions;
    public IReadOnlyList<int> FpsOptions => Presets.FpsOptions;
    public IReadOnlyList<ResolutionPreset> CameraResolutions => Presets.CameraResolutions;
    public IReadOnlyList<int> CameraFpsOptions => Presets.CameraFpsOptions;
    public IReadOnlyList<EncoderChoice> Encoders { get; } = Enum.GetValues<EncoderChoice>();
    public IReadOnlyList<CaptureMethod> CaptureMethods { get; } = Enum.GetValues<CaptureMethod>();
    public IReadOnlyList<string> CameraFacings { get; } = ["back", "front"];
    public ObservableCollection<MonitorChoice> Monitors { get; } = new();

    public SettingsViewModel(StreamSettings settings)
    {
        _s = settings.Clone();
        RefreshMonitors();
    }

    public void RefreshMonitors()
    {
        Monitors.Clear();
        Monitors.Add(new MonitorChoice(-1, "Automatic (2nd screen if present)"));
        foreach (var m in MonitorEnumerator.GetAll()) Monitors.Add(new MonitorChoice(m.Index, m.ToString()));
        Raise(nameof(SelectedMonitor));
    }

    private void Update(Action<StreamSettings> change, params string[] names)
    {
        change(_s);
        foreach (var n in names) Raise(n);
        Changed?.Invoke(_s.Clone());
    }

    // ---- display ----
    public bool StreamEnabled { get => _s.StreamEnabled; set => Update(s => s.StreamEnabled = value, nameof(StreamEnabled)); }

    public ResolutionPreset SelectedResolution
    {
        get => Presets.Resolutions.FirstOrDefault(r => r.Width == _s.Width && r.Height == _s.Height) ?? Presets.Resolutions[3];
        set { if (value != null) Update(s => { s.Width = value.Width; s.Height = value.Height; }, nameof(SelectedResolution)); }
    }

    public bool AutoResolution { get => _s.AutoResolution; set => Update(s => s.AutoResolution = value, nameof(AutoResolution)); }
    public int Fps { get => _s.Fps; set => Update(s => s.Fps = value, nameof(Fps)); }

    public double BitrateMbps
    {
        get => _s.BitrateKbps / 1000.0;
        set => Update(s => s.BitrateKbps = (int)Math.Round(value * 1000), nameof(BitrateMbps), nameof(BitrateText));
    }
    public string BitrateText => $"{BitrateMbps:0.#} Mbps";

    /// <summary>Bitrate limit used only while connected over Wi-Fi.</summary>
    public double WifiBitrateMbps
    {
        get => _s.WifiBitrateKbps / 1000.0;
        set => Update(s => s.WifiBitrateKbps = (int)Math.Round(value * 1000), nameof(WifiBitrateMbps), nameof(WifiBitrateText));
    }
    public string WifiBitrateText => $"{WifiBitrateMbps:0.#} Mbps";

    public MonitorChoice? SelectedMonitor
    {
        get => Monitors.FirstOrDefault(m => m.Index == _s.MonitorIndex) ?? Monitors.FirstOrDefault();
        set { if (value != null) Update(s => s.MonitorIndex = value.Index, nameof(SelectedMonitor)); }
    }

    public EncoderChoice Encoder { get => _s.Encoder; set => Update(s => s.Encoder = value, nameof(Encoder)); }
    public CaptureMethod Capture { get => _s.Capture; set => Update(s => s.Capture = value, nameof(Capture)); }
    public bool TouchInput { get => _s.TouchInput; set => Update(s => s.TouchInput = value, nameof(TouchInput)); }

    // ---- camera ----
    public bool CameraEnabled { get => _s.CameraEnabled; set => Update(s => s.CameraEnabled = value, nameof(CameraEnabled)); }
    public string CameraFacing { get => _s.CameraFacing; set => Update(s => s.CameraFacing = value, nameof(CameraFacing)); }

    public ResolutionPreset SelectedCameraResolution
    {
        get => Presets.CameraResolutions.FirstOrDefault(r => r.Width == _s.CameraWidth && r.Height == _s.CameraHeight) ?? Presets.CameraResolutions[1];
        set { if (value != null) Update(s => { s.CameraWidth = value.Width; s.CameraHeight = value.Height; }, nameof(SelectedCameraResolution)); }
    }

    public int CameraFps { get => _s.CameraFps; set => Update(s => s.CameraFps = value, nameof(CameraFps)); }

    public double CameraQuality
    {
        get => _s.CameraQuality;
        set => Update(s => s.CameraQuality = (int)Math.Round(value), nameof(CameraQuality), nameof(CameraQualityText));
    }
    public string CameraQualityText => $"{_s.CameraQuality}%";

    // ---- connection ----
    public bool AutoUsb { get => _s.AutoUsb; set => Update(s => s.AutoUsb = value, nameof(AutoUsb)); }
}
