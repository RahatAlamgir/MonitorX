namespace MonitorX.Core.Settings;

public enum CaptureMethod { Gdi, DesktopDuplication }

public enum EncoderChoice { Auto, Nvidia, Intel, Amd, Software }

/// <summary>Everything the user can control from the PC. Saved as JSON.</summary>
public sealed class StreamSettings
{
    public const int DefaultPort = 27183;

    // Display
    public bool StreamEnabled { get; set; } = true;
    public int Width { get; set; } = 1920;
    public int Height { get; set; } = 1080;
    /// <summary>When true, Width/Height is a maximum box and the phone's aspect ratio is used.</summary>
    public bool AutoResolution { get; set; } = true;
    public int Fps { get; set; } = 60;
    public int BitrateKbps { get; set; } = 12000;
    /// <summary>Upper limit for the video bitrate over Wi-Fi (USB uses <see cref="BitrateKbps"/>). Lower = smaller frames = less delay.</summary>
    public int WifiBitrateKbps { get; set; } = 6000;
    /// <summary>-1 = automatic (first non-primary monitor, else primary).</summary>
    public int MonitorIndex { get; set; } = -1;
    public CaptureMethod Capture { get; set; } = CaptureMethod.DesktopDuplication; // GPU capture: less CPU/RAM than GDI
    public EncoderChoice Encoder { get; set; } = EncoderChoice.Auto;
    public bool TouchInput { get; set; } = true;

    // Camera
    public bool CameraEnabled { get; set; }
    public string CameraFacing { get; set; } = "back";
    public int CameraWidth { get; set; } = 1280;
    public int CameraHeight { get; set; } = 720;
    public int CameraFps { get; set; } = 30;
    public int CameraQuality { get; set; } = 70;

    // Connection
    public bool AutoUsb { get; set; } = true;
    public int Port { get; set; } = DefaultPort;
    public string PairingPin { get; set; } = "";

    public StreamSettings Clone() => (StreamSettings)MemberwiseClone();

    /// <summary>True if the video pipeline must be rebuilt for the new settings.</summary>
    public bool RequiresEncoderRestart(StreamSettings other) =>
        Width != other.Width || Height != other.Height || AutoResolution != other.AutoResolution ||
        Fps != other.Fps || BitrateKbps != other.BitrateKbps || WifiBitrateKbps != other.WifiBitrateKbps || MonitorIndex != other.MonitorIndex ||
        Capture != other.Capture || Encoder != other.Encoder;
}
