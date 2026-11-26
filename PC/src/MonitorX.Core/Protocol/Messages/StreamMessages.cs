namespace MonitorX.Core.Protocol.Messages;

/// <summary>Tells the phone what video is coming. A change in size makes the phone rebuild its decoder.</summary>
public sealed record ConfigMessage(int Width, int Height, int Fps, int BitrateKbps, bool StreamOn);

/// <summary>Touch from the phone. X/Y are 0..1 of the video frame.</summary>
public sealed record TouchMessage(string Action, float X, float Y);
