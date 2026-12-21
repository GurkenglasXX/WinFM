namespace WinFM.Core.Windows;

public interface IWindowEnumerator
{
    IReadOnlyList<WindowInfo> GetSwitchableWindows();
}
