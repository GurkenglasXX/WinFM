namespace WinFM.Core.Hotkeys;

// For combinations RegisterHotKey cannot take (Win combos, Copilot key). Pressed is raised on the thread pool.
public sealed class LowLevelHookHotkeyService : IHotkeyService
{
    private readonly KeyboardHook _hook;

    public LowLevelHookHotkeyService(HotkeyGesture gesture)
    {
        _hook = new KeyboardHook(new HotkeyMatcher(gesture).OnKey, () => Pressed?.Invoke(this, EventArgs.Empty));
    }

    public event EventHandler? Pressed;

    public bool Register() => _hook.Install();

    public void Dispose() => _hook.Dispose();
}
