using System.Diagnostics;
using System.Text;

namespace MonitorX.Core.Video;

/// <summary>Runs one ffmpeg process and turns its stdout into <see cref="EncodedUnit"/>s.</summary>
public sealed class FfmpegEncoder : IDisposable
{
    private readonly string _ffmpegPath;
    private readonly EncoderOptions _options;
    private readonly AnnexBParser _parser = new();
    private readonly StringBuilder _errors = new();
    private Process? _process;
    private CancellationTokenSource? _cts;

    public event Action<EncodedUnit>? UnitReady;
    /// <summary>Raised when ffmpeg stops by itself (error or finished). Argument = last error text.</summary>
    public event Action<string>? Exited;

    public FfmpegEncoder(string ffmpegPath, EncoderOptions options)
    {
        _ffmpegPath = ffmpegPath;
        _options = options;
        _parser.UnitReady += u => UnitReady?.Invoke(u);
    }

    public EncoderOptions Options => _options;

    public string LastError => _errors.ToString().Trim();

    public void Start()
    {
        var psi = new ProcessStartInfo(_ffmpegPath, EncoderArgsBuilder.Build(_options))
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        _process = Process.Start(psi) ?? throw new InvalidOperationException("Could not start ffmpeg.");
        _cts = new CancellationTokenSource();
        _process.ErrorDataReceived += (_, e) => { if (e.Data != null) lock (_errors) _errors.AppendLine(e.Data); };
        _process.BeginErrorReadLine();
        _ = Task.Run(() => ReadLoop(_process, _cts.Token));
    }

    private async Task ReadLoop(Process process, CancellationToken ct)
    {
        var buffer = new byte[64 * 1024];
        var stdout = process.StandardOutput.BaseStream;
        try
        {
            while (!ct.IsCancellationRequested)
            {
                int n = await stdout.ReadAsync(buffer, ct).ConfigureAwait(false);
                if (n == 0) break;
                _parser.Push(buffer.AsSpan(0, n));
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { lock (_errors) _errors.AppendLine(ex.Message); }

        if (!ct.IsCancellationRequested) Exited?.Invoke(LastError);
    }

    public void Stop()
    {
        try { _cts?.Cancel(); } catch (ObjectDisposedException) { }
        try
        {
            if (_process is { HasExited: false }) _process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException) { }
    }

    public void Dispose()
    {
        Stop();
        _process?.Dispose();
        _cts?.Dispose();
    }
}
