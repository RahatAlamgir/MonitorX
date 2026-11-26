namespace MonitorX.Core.Protocol.Messages;

public sealed record HelloMessage(
    string Device,
    string Model,
    int ScreenWidth,
    int ScreenHeight,
    int Density,
    string AppVersion,
    string? Pin);

public sealed record HelloAck(bool Ok, string PcName, string? Error);

public sealed record StatsMessage(int Fps, int DecodeMs, int Battery, int Dropped);
