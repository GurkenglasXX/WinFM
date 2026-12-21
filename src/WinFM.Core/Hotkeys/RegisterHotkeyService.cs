using WinFM.Core.Native;

namespace WinFM.Core.Hotkeys;

/// <summary>RegisterHotKey auf ein Fenster des Aufrufers; WM_HOTKEY muss über <see cref="ProcessMessage"/> hereingereicht werden.</summary>
public sealed class RegisterHotkeyService(nint window, uint modifiers, uint virtualKey) : IHotkeyService
{
    public const uint MOD_ALT = 0x1;
    public const uint MOD_CONTROL = 0x2;
    public const uint MOD_SHIFT = 0x4;
    public const uint MOD_WIN = 0x8;
    public const uint MOD_NOREPEAT = 0x4000;
    public const uint VK_SPACE = 0x20;
    public const int WM_HOTKEY = 0x0312;

    private const int HotkeyId = 0x5746;
    private bool _registered;

    public event EventHandler? Pressed;

    public bool Register()
    {
        _registered = NativeMethods.RegisterHotKey(window, HotkeyId, modifiers | MOD_NOREPEAT, virtualKey);
        return _registered;
    }

    public bool ProcessMessage(int msg, nint wParam)
    {
        if (msg != WM_HOTKEY || wParam != HotkeyId) return false;
        Pressed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public void Dispose()
    {
        if (_registered) NativeMethods.UnregisterHotKey(window, HotkeyId);
        _registered = false;
    }
}
