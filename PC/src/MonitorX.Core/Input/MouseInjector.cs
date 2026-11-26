using System.Runtime.InteropServices;

namespace MonitorX.Core.Input;

/// <summary>Turns phone touches into Windows mouse input (finger down = left button down).</summary>
public static class MouseInjector
{
    private const uint LeftDown = 0x0002;
    private const uint LeftUp = 0x0004;

    public static void Apply(string action, int screenX, int screenY)
    {
        if (!OperatingSystem.IsWindows()) return;
        SetCursorPos(screenX, screenY);
        if (action == "down") mouse_event(LeftDown, 0, 0, 0, UIntPtr.Zero);
        else if (action == "up") mouse_event(LeftUp, 0, 0, 0, UIntPtr.Zero);
    }

    [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);

    [DllImport("user32.dll")]
    private static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extraInfo);
}
