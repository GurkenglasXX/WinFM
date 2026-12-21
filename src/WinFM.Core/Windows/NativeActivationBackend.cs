using System.Runtime.InteropServices;
using static WinFM.Core.Native.NativeMethods;

namespace WinFM.Core.Windows;

public sealed class NativeActivationBackend : IActivationBackend
{
    public bool IsMinimized(nint handle) => IsIconic(handle);

    public void Restore(nint handle) => ShowWindow(handle, SW_RESTORE);

    public nint GetForeground() => GetForegroundWindow();

    public void SetForeground(nint handle) => SetForegroundWindow(handle);

    public void SetForegroundAttached(nint handle)
    {
        uint fgThread = GetWindowThreadProcessId(GetForegroundWindow(), out _);
        uint self = GetCurrentThreadId();
        bool attached = fgThread != 0 && fgThread != self && AttachThreadInput(self, fgThread, true);
        try
        {
            BringWindowToTop(handle);
            SetForegroundWindow(handle);
        }
        finally
        {
            if (attached) AttachThreadInput(self, fgThread, false);
        }
    }

    // An empty mouse input counts as user input and lifts the foreground lock,
    // without the side effect of an Alt press activating the target's menu bar.
    public void SetForegroundAfterInput(nint handle)
    {
        SendInput(1, [new INPUT { Type = INPUT_MOUSE }], Marshal.SizeOf<INPUT>());
        SetForegroundWindow(handle);
    }
}
