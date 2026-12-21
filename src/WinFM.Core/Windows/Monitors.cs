using System.Runtime.InteropServices;
using static WinFM.Core.Native.NativeMethods;

namespace WinFM.Core.Windows;

public static class Monitors
{
    /// <summary>Monitor-Rechteck (physische Pixel) des Monitors unter dem Mauszeiger.</summary>
    public static WindowBounds UnderCursor()
    {
        GetCursorPos(out var pt);
        var mon = MonitorFromPoint(pt, MONITOR_DEFAULTTONEAREST);
        var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        GetMonitorInfo(mon, ref mi);
        var r = mi.rcMonitor;
        return new WindowBounds(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
    }

    public static void MoveWindow(nint hwnd, int x, int y, int width, int height) =>
        SetWindowPos(hwnd, 0, x, y, width, height, SWP_NOZORDER | SWP_NOACTIVATE);
}