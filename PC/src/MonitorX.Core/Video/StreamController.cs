using System.Diagnostics;
using MonitorX.Core.Net;
using MonitorX.Core.Protocol;
using MonitorX.Core.Settings;

namespace MonitorX.Core.Video;

/// <summary>Starts the encoder (trying hardware first) and forwards its output to the phone.</summary>
public sealed class StreamController : IDisposable
{
    private FfmpegEncoder? _encoder;
    private PhoneSession? _session;
    private readonly Stopwatch _clock = new();

    public bool IsRunning => _encoder != null;
    public EncoderKind? ActiveEncoder => _encoder?.Options.Kind;

    public event Action<string>? Log;
    /// <summary>Raised if the pipeline dies after having started.</summary>
    public event Action<string>? Failed;

    public async Task<bool> StartAsync(
        PhoneSession session, StreamSettings settings, MonitorInfo monitor, int width, int height, CancellationToken ct = default)
    {
        Stop();

        string? ffmpeg = FfmpegLocator.Find();
        if (ffmpeg == null)
        {
            Failed?.Invoke("ffmpeg.exe not found. Run scripts\\setup-tools.ps1 once, then try again.");
            return false;
        }

        var available = await EncoderProbe.AvailableAsync(ffmpeg, ct).ConfigureAwait(false);
        // Try the chosen capture method first; if nothing works with it, fall back to the older GDI capture.
        var captures = settings.Capture == CaptureMethod.Gdi
            ? new[] { CaptureMethod.Gdi }
            : new[] { settings.Capture, CaptureMethod.Gdi };
        var attempts = captures.SelectMany(c => EncoderProbe.Candidates(settings.Encoder, available).Select(k => (Capture: c, Kind: k)));

        foreach (var (capture, kind) in attempts)
        {
            var options = new EncoderOptions(width, height, settings.Fps, settings.BitrateKbps, monitor, capture, kind);
            Log?.Invoke($"Trying {EncoderArgsBuilder.EncoderName(kind)} + {capture} capture at {width}x{height} {settings.Fps}fps…");

            var encoder = new FfmpegEncoder(ffmpeg, options);
            var firstFrame = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            EncodedUnit? first = null;
            encoder.UnitReady += u => { first ??= u; firstFrame.TrySetResult(true); };
            encoder.Exited += _ => firstFrame.TrySetResult(false);
            encoder.Start();

            var done = await Task.WhenAny(firstFrame.Task, Task.Delay(5000, ct)).ConfigureAwait(false);
            if (done == firstFrame.Task && firstFrame.Task.Result)
            {
                Attach(encoder, session);
                if (first != null) OnUnit(first); // don't lose the first keyframe
                Log?.Invoke($"Streaming with {EncoderArgsBuilder.EncoderName(kind)}.");
                return true;
            }

            string err = encoder.LastError;
            encoder.Dispose();
            Log?.Invoke($"{EncoderArgsBuilder.EncoderName(kind)} did not work. {FirstLine(err)}");
        }

        Failed?.Invoke("No encoder could start. Check that the chosen monitor exists and ffmpeg works.");
        return false;
    }

    private void Attach(FfmpegEncoder encoder, PhoneSession session)
    {
        _encoder = encoder;
        _session = session;
        _clock.Restart();
        encoder.UnitReady += OnUnit;
        encoder.Exited += err =>
        {
            if (!ReferenceEquals(_encoder, encoder)) return;
            Failed?.Invoke($"Encoder stopped. {FirstLine(err)}");
        };
    }

    private void OnUnit(EncodedUnit unit)
    {
        var session = _session;
        if (session == null) return;
        var flags = (unit.IsKeyFrame ? VideoFlags.KeyFrame : VideoFlags.None) | (unit.HasConfig ? VideoFlags.HasConfig : VideoFlags.None);
        session.SendVideo(flags, _clock.ElapsedTicks * 1_000_000L / Stopwatch.Frequency, unit.Data);
    }

    public void Stop()
    {
        var encoder = _encoder;
        _encoder = null;
        _session = null;
        encoder?.Dispose();
    }

    public void Dispose() => Stop();

    private static string FirstLine(string text) =>
        text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? "";
}
