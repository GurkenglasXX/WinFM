using static WinFM.Core.Native.NativeMethods;

namespace WinFM.Core.Windows;

public static class WindowCommands
{
    // The desktop itself; takes the foreground when no window should have it.
    public static nint ShellWindow => GetShellWindow();

    // Same as the X in the title bar: the app may still ask to save or refuse.
    public static bool RequestClose(nint handle) => PostMessage(handle, WM_CLOSE, 0, 0);

    public static bool Exists(nint handle) => IsWindow(handle);
}
