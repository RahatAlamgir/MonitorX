namespace MonitorX.Core.Protocol;

/// <summary>Message ids on the wire. Keep in sync with Plan/PROTOCOL.md and the Android MessageType.kt.</summary>
public enum MessageType : byte
{
    Hello = 1,
    HelloAck = 2,
    Config = 3,
    Video = 4,
    Touch = 5,
    CameraFrame = 6,
    CameraControl = 7,
    FileListReq = 8,
    FileListResp = 9,
    FileGet = 10,
    FileData = 11,
    FilePutStart = 12,
    FilePutChunk = 13,
    FilePutEnd = 14,
    FilePutResult = 15,
    Ping = 16,
    Pong = 17,
    Bye = 18,
    Stats = 19,
}
