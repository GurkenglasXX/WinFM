namespace WinFM.Core.Hotkeys;

public interface IHotkeyService : IDisposable
{
    event EventHandler? Pressed;
    bool Register();
}
