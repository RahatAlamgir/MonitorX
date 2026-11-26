using MonitorX.Core.Protocol;
using MonitorX.Core.Protocol.Messages;

namespace MonitorX.Core.Net;

/// <summary>Phone storage access: list, download and upload. One file operation at a time.</summary>
public sealed partial class PhoneSession
{
    private const int ChunkSize = 256 * 1024;
    private static readonly TimeSpan ReplyTimeout = TimeSpan.FromSeconds(20);

    private readonly SemaphoreSlim _fileLock = new(1, 1);
    private TaskCompletionSource<FileListResponse>? _listTcs;
    private TaskCompletionSource? _downloadTcs;
    private Stream? _downloadTarget;
    private IProgress<long>? _downloadProgress;
    private long _downloaded;
    private TaskCompletionSource<FilePutResult>? _putTcs;

    public async Task<FileListResponse> ListFilesAsync(string path, CancellationToken ct = default)
    {
        await _fileLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            _listTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
            SendJson(MessageType.FileListReq, new FileListRequest(path));
            return await _listTcs.Task.WaitAsync(ReplyTimeout, ct).ConfigureAwait(false);
        }
        finally { _listTcs = null; _fileLock.Release(); }
    }

    public async Task DownloadAsync(string remotePath, Stream target, IProgress<long>? progress = null, CancellationToken ct = default)
    {
        await _fileLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            _downloadTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
            _downloadTarget = target;
            _downloadProgress = progress;
            _downloaded = 0;
            SendJson(MessageType.FileGet, new FileGetRequest(remotePath));
            await _downloadTcs.Task.WaitAsync(ct).ConfigureAwait(false);
        }
        finally { _downloadTcs = null; _downloadTarget = null; _downloadProgress = null; _fileLock.Release(); }
    }

    public async Task UploadAsync(Stream source, string remotePath, IProgress<long>? progress = null, CancellationToken ct = default)
    {
        await _fileLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            _putTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
            SendJson(MessageType.FilePutStart, new FilePutStart(remotePath, source.CanSeek ? source.Length : -1));

            var buffer = new byte[ChunkSize];
            long sent = 0;
            int n;
            while ((n = await source.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
            {
                while (Interlocked.Read(ref _queuedBytes) > MaxQueuedBytes) await Task.Delay(5, ct).ConfigureAwait(false);
                Send(MessageType.FilePutChunk, buffer.AsSpan(0, n));
                sent += n;
                progress?.Report(sent);
            }
            Send(MessageType.FilePutEnd, ReadOnlySpan<byte>.Empty);

            var result = await _putTcs.Task.WaitAsync(ReplyTimeout, ct).ConfigureAwait(false);
            if (!result.Ok) throw new IOException(result.Error ?? "Upload failed.");
        }
        finally { _putTcs = null; _fileLock.Release(); }
    }

    private void HandleFileReply(Frame frame)
    {
        switch (frame.Type)
        {
            case MessageType.FileListResp:
                var list = Json.Deserialize<FileListResponse>(frame.Payload);
                if (list != null) _listTcs?.TrySetResult(list);
                break;

            case MessageType.FileData when frame.Payload.Length >= 1:
                byte flags = frame.Payload[0];
                if ((flags & 2) != 0)
                {
                    _downloadTcs?.TrySetException(new IOException(System.Text.Encoding.UTF8.GetString(frame.Payload, 1, frame.Payload.Length - 1)));
                    break;
                }
                try
                {
                    _downloadTarget?.Write(frame.Payload, 1, frame.Payload.Length - 1);
                    _downloaded += frame.Payload.Length - 1;
                    _downloadProgress?.Report(_downloaded);
                    if ((flags & 1) != 0) _downloadTcs?.TrySetResult();
                }
                catch (Exception ex) { _downloadTcs?.TrySetException(ex); }
                break;

            case MessageType.FilePutResult:
                var res = Json.Deserialize<FilePutResult>(frame.Payload);
                if (res != null) _putTcs?.TrySetResult(res);
                break;
        }
    }

    private void FailPendingFileOps(Exception ex)
    {
        _listTcs?.TrySetException(ex);
        _downloadTcs?.TrySetException(ex);
        _putTcs?.TrySetException(ex);
    }
}
