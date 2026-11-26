namespace MonitorX.Core.Protocol;

/// <summary>One decoded wire frame.</summary>
public readonly record struct Frame(MessageType Type, byte[] Payload);
