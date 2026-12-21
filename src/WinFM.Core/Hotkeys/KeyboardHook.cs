using System.Runtime.InteropServices;

namespace WinFM.Core.Hotkeys;

// Global WH_KEYBOARD_LL hook on its own thread with a message loop; onKey decides per key event, onFire runs on the thread pool.
// Like every non-elevated hook it sees no keys while an elevated window has the focus (UIPI).
public sealed class KeyboardHook(Func<uint, bool, HotkeyModifiers, KeyAction> onKey, Action onFire) : IDisposable
{
    // Unassigned virtual key: pressing it between Win down and Win up stops the start menu from opening.
    private const uint DummyVk = 0xE8;

    private HookProc? _proc;
    private Thread? _thread;
    private uint _threadId;

    public bool Install()
    {
        bool installed = false;
        using var ready = new ManualResetEventSlim();
        _thread = new Thread(() =>
        {
            _threadId = GetCurrentThreadId();
            _proc = OnKey;
            nint hook = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, GetModuleHandle(null), 0);
            installed = hook != 0;
            ready.Set();
            if (!installed) return;
            try
            {
                while (GetMessage(out var msg, 0, 0, 0) > 0)
                {
                    TranslateMessage(ref msg);
                    DispatchMessage(ref msg);
                }
            }
            finally
            {
                UnhookWindowsHookEx(hook);
            }
        })
        { IsBackground = true, Name = "WinFM.KeyboardHook" };
        _thread.Start();
        ready.Wait();
        return installed;
    }

    private nint OnKey(int code, nint wParam, nint lParam)
    {
        if (code >= 0)
        {
            var info = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
            if (info.vkCode != DummyVk)
            {
                bool down = wParam is WM_KEYDOWN or WM_SYSKEYDOWN;
                var held = HeldModifiers();
                var action = onKey(info.vkCode, down, held);
                if (action == KeyAction.Fire)
                {
                    if ((held & (HotkeyModifiers.Win | HotkeyModifiers.Alt)) != 0) PressDummy();
                    ThreadPool.QueueUserWorkItem(_ => onFire());
                }
                if (action != KeyAction.Pass) return 1;
            }
        }
        return CallNextHookEx(0, code, wParam, lParam);
    }

    public static bool IsForeground(nint window) => GetForegroundWindow() == window;

    private static HotkeyModifiers HeldModifiers()
    {
        static bool Down(int vk) => GetAsyncKeyState(vk) < 0;
        var held = HotkeyModifiers.None;
        if (Down(0x11)) held |= HotkeyModifiers.Ctrl;
        if (Down(0x12)) held |= HotkeyModifiers.Alt;
        if (Down(0x10)) held |= HotkeyModifiers.Shift;
        if (Down(0x5B) || Down(0x5C)) held |= HotkeyModifiers.Win;
        return held;
    }

    private static void PressDummy()
    {
        INPUT[] inputs =
        [
            new() { Type = INPUT_KEYBOARD, Vk = (ushort)DummyVk },
            new() { Type = INPUT_KEYBOARD, Vk = (ushort)DummyVk, Flags = KEYEVENTF_KEYUP },
        ];
        SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());
    }

    public void Dispose()
    {
        if (_thread is null) return;
        PostThreadMessage(_threadId, WM_QUIT, 0, 0);
        _thread.Join(TimeSpan.FromSeconds(2));
        _thread = null;
    }

    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x100, WM_SYSKEYDOWN = 0x104;
    private const uint WM_QUIT = 0x12;
    private const uint INPUT_KEYBOARD = 1, KEYEVENTF_KEYUP = 0x2;

    private delegate nint HookProc(int code, nint wParam, nint lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct KBDLLHOOKSTRUCT { public uint vkCode, scanCode, flags, time; public nint dwExtraInfo; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MSG { public nint hwnd; public uint message; public nint wParam, lParam; public uint time; public int x, y; }

    [StructLayout(LayoutKind.Explicit, Size = 40)]
    private struct INPUT
    {
        [FieldOffset(0)] public uint Type;
        [FieldOffset(8)] public ushort Vk;
        [FieldOffset(12)] public uint Flags;
    }

    [DllImport("user32.dll", SetLastError = true)] private static extern nint SetWindowsHookEx(int idHook, HookProc fn, nint hMod, uint threadId);
    [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(nint hook);
    [DllImport("user32.dll")] private static extern nint CallNextHookEx(nint hook, int code, nint wParam, nint lParam);
    [DllImport("user32.dll")] private static extern int GetMessage(out MSG msg, nint hwnd, uint min, uint max);
    [DllImport("user32.dll")] private static extern bool TranslateMessage(ref MSG msg);
    [DllImport("user32.dll")] private static extern nint DispatchMessage(ref MSG msg);
    [DllImport("user32.dll")] private static extern bool PostThreadMessage(uint threadId, uint msg, nint wParam, nint lParam);
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vk);
    [DllImport("user32.dll")] private static extern uint SendInput(uint count, INPUT[] inputs, int size);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern nint GetModuleHandle(string? name);
}
