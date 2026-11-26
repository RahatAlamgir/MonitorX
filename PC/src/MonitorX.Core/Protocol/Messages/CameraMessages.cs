namespace MonitorX.Core.Protocol.Messages;

/// <summary>PC → phone: start/stop the camera and choose how it streams.</summary>
public sealed record CameraControl(bool On, string Facing, int Width, int Height, int Fps, int Quality);
