namespace WinFM.Core.Windows;

public sealed class WindowActivator(IActivationBackend backend) : IWindowActivator
{
    public ActivationMethod Activate(nint handle)
    {
        if (backend.IsMinimized(handle)) backend.Restore(handle);

        backend.SetForeground(handle);
        if (backend.GetForeground() == handle) return ActivationMethod.Direct;

        backend.SetForegroundAttached(handle);
        if (backend.GetForeground() == handle) return ActivationMethod.AttachThreadInput;

        backend.SetForegroundAfterInput(handle);
        if (backend.GetForeground() == handle) return ActivationMethod.SyntheticInput;

        return ActivationMethod.Failed;
    }
}
