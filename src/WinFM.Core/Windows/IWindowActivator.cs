namespace WinFM.Core.Windows;

public interface IWindowActivator
{
    bool Activate(nint handle);
}
