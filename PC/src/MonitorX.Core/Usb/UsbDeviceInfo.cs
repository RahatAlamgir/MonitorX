namespace MonitorX.Core.Usb;

/// <summary>A phone seen by adb. State is "device" when ready, "unauthorized" until USB debugging is allowed.</summary>
public sealed record UsbDeviceInfo(string Serial, string State, string Model)
{
    public bool IsReady => State == "device";
    public override string ToString() => $"{(string.IsNullOrEmpty(Model) ? Serial : Model)} ({State})";
}
