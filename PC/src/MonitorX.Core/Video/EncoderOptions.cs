using MonitorX.Core.Settings;

namespace MonitorX.Core.Video;

public enum EncoderKind { Nvenc, QuickSync, Amf, Software }

/// <summary>Everything needed to start one capture+encode pipeline.</summary>
public sealed record EncoderOptions(
    int Width,
    int Height,
    int Fps,
    int BitrateKbps,
    MonitorInfo Monitor,
    CaptureMethod Capture,
    EncoderKind Kind);
