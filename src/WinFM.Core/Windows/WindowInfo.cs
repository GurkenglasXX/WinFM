namespace WinFM.Core.Windows;

public sealed record WindowInfo(
    nint Handle,
    string Title,
    int ProcessId,
    string ProcessName,
    string ClassName,
    bool IsMinimized,
    WindowBounds Bounds,
    Guid? DesktopId,
    bool OnOtherDesktop = false);

public readonly record struct WindowBounds(int Left, int Top, int Width, int Height);
