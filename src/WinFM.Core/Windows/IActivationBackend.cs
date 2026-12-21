namespace WinFM.Core.Windows;

public interface IActivationBackend
{
    bool IsMinimized(nint handle);
    void Restore(nint handle);
    nint GetForeground();
    void SetForeground(nint handle);
    void SetForegroundAttached(nint handle);
    void SetForegroundAfterInput(nint handle);
}
