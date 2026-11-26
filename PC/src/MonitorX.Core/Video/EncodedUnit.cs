namespace MonitorX.Core.Video;

/// <summary>One H.264 access unit (a whole picture) in Annex-B format.</summary>
public sealed record EncodedUnit(byte[] Data, bool IsKeyFrame, bool HasConfig);
