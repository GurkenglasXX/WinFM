using System;
using System.Runtime.InteropServices;

public static class HostWindow
{
    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MONITORINFOEX
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szDevice;
    }

    [StructLayout(LayoutKind.Explicit, Size = 40)]
    private struct INPUT { [FieldOffset(0)] public uint Type; }

    private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdc, IntPtr rect, IntPtr data);

    [DllImport("user32.dll")] private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr ctx);
    [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc proc, IntPtr data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFOEX info);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hwnd, int cmd);
    [DllImport("user32.dll")] private static extern bool IsZoomed(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out int pid);
    [DllImport("user32.dll")] private static extern uint SendInput(uint count, INPUT[] inputs, int size);

    private static readonly IntPtr PerMonitorAwareV2 = new IntPtr(-4);
    private const uint SWP_NOZORDER = 0x4, SWP_NOACTIVATE = 0x10;
    private const int SW_SHOWNOACTIVATE = 4;

    public static IntPtr Foreground() { return GetForegroundWindow(); }

    public static int ForegroundProcessId()
    {
        int pid;
        GetWindowThreadProcessId(GetForegroundWindow(), out pid);
        return pid;
    }

    // Moves the window onto the work area of the given monitor without activating it.
    public static bool MoveToMonitor(IntPtr hwnd, string device)
    {
        IntPtr old = SetThreadDpiAwarenessContext(PerMonitorAwareV2);
        try
        {
            RECT? work = null;
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (h, dc, r, d) =>
            {
                var info = new MONITORINFOEX { cbSize = Marshal.SizeOf(typeof(MONITORINFOEX)) };
                if (GetMonitorInfo(h, ref info) && string.Equals(info.szDevice, device, StringComparison.OrdinalIgnoreCase))
                    work = info.rcWork;
                return true;
            }, IntPtr.Zero);
            if (work == null) return false;

            if (IsZoomed(hwnd)) ShowWindow(hwnd, SW_SHOWNOACTIVATE);
            RECT w = work.Value;
            return SetWindowPos(hwnd, IntPtr.Zero, w.Left, w.Top, w.Right - w.Left, w.Bottom - w.Top, SWP_NOZORDER | SWP_NOACTIVATE);
        }
        finally
        {
            SetThreadDpiAwarenessContext(old);
        }
    }

    // An empty mouse input lifts the foreground lock, so the previous window can get the focus back.
    public static bool GiveForegroundBack(IntPtr previous)
    {
        SendInput(1, new[] { new INPUT { Type = 0 } }, Marshal.SizeOf(typeof(INPUT)));
        SetForegroundWindow(previous);
        return GetForegroundWindow() == previous;
    }
}
