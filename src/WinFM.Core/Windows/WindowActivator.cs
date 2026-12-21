using static WinFM.Core.Native.NativeMethods;

namespace WinFM.Core.Windows;

public sealed class WindowActivator : IWindowActivator
{
    public bool Activate(nint handle) => SetForegroundWindow(handle);
}
