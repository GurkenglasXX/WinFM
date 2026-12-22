namespace WinFM.Core.Desktops;

public sealed record DesktopInfo(Guid Id, string Name, bool IsCurrent);

// Calls throw COMException when the shell refuses or is not running.
public interface IVirtualDesktopService : IDisposable
{
    IReadOnlyList<DesktopInfo> GetDesktops();
    void Switch(Guid desktop);
    Guid Create();

    // Windows of the removed desktop move to its neighbour.
    void Remove(Guid desktop);

    // An empty name brings back the default ("Desktop 1").
    void Rename(Guid desktop, string name);
    void MoveWindow(nint hwnd, Guid desktop);
}
