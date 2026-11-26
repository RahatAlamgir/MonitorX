namespace MonitorX.Core.Protocol.Messages;

public sealed record FileEntry(string Name, bool IsDir, long Size, long Modified);

public sealed record FileListRequest(string Path);

public sealed record FileListResponse(string Path, List<FileEntry> Entries, string? Error);

public sealed record FileGetRequest(string Path);

public sealed record FilePutStart(string Path, long Size);

public sealed record FilePutResult(bool Ok, string? Error);
