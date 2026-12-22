using System.Runtime.InteropServices;

namespace WinFM.Probe;

internal static partial class Keys
{
    private const uint INPUT_KEYBOARD = 1;
    private const uint KEYEVENTF_KEYUP = 0x2;

    [StructLayout(LayoutKind.Explicit, Size = 40)]
    private struct INPUT
    {
        [FieldOffset(0)] public uint Type;
        [FieldOffset(8)] public ushort Vk;
        [FieldOffset(10)] public ushort Scan;
        [FieldOffset(12)] public uint Flags;
        [FieldOffset(16)] public uint Time;
        [FieldOffset(24)] public nint ExtraInfo;
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial uint SendInput(uint cInputs, [In] INPUT[] pInputs, int cbSize);

    private static readonly Dictionary<string, ushort> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ctrl"] = 0x11, ["alt"] = 0x12, ["shift"] = 0x10, ["win"] = 0x5B,
        ["space"] = 0x20, ["enter"] = 0x0D, ["esc"] = 0x1B, ["tab"] = 0x09, ["back"] = 0x08,
        ["left"] = 0x25, ["up"] = 0x26, ["right"] = 0x27, ["down"] = 0x28,
        ["f23"] = 0x86,
    };

    public static ushort Parse(string name)
    {
        if (Names.TryGetValue(name, out var vk)) return vk;
        if (name.Length == 1 && char.IsAsciiLetterOrDigit(name[0])) return char.ToUpperInvariant(name[0]);
        throw new ArgumentException($"Unbekannte Taste: {name}");
    }

    /// <summary>"ctrl+alt+space" drückt alle Tasten der Reihe nach und lässt sie rückwärts los.</summary>
    public static bool SendCombo(string combo)
    {
        var vks = combo.Split('+').Select(Parse).ToArray();
        var inputs = vks.Select(v => Key(v, false)).Concat(vks.Reverse().Select(v => Key(v, true))).ToArray();
        return SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>()) == inputs.Length;
    }

    public static bool SendText(string text)
    {
        foreach (char c in text)
            if (!SendCombo(c == ' ' ? "space" : c.ToString())) return false;
        return true;
    }

    private static INPUT Key(ushort vk, bool up) =>
        new() { Type = INPUT_KEYBOARD, Vk = vk, Flags = up ? KEYEVENTF_KEYUP : 0 };

    private const uint INPUT_MOUSE = 0;
    private const uint MOUSEEVENTF_MOVE = 0x1, MOUSEEVENTF_LEFTDOWN = 0x2, MOUSEEVENTF_LEFTUP = 0x4;

    [StructLayout(LayoutKind.Explicit, Size = 40)]
    private struct MOUSE_INPUT
    {
        [FieldOffset(0)] public uint Type;
        [FieldOffset(8)] public int Dx;
        [FieldOffset(12)] public int Dy;
        [FieldOffset(16)] public uint MouseData;
        [FieldOffset(20)] public uint Flags;
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial uint SendInput(uint cInputs, [In] MOUSE_INPUT[] pInputs, int cbSize);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetCursorPos(int x, int y);

    /// <summary>Moves to physical screen coordinates, waits so hover effects react, then left-clicks.</summary>
    public static bool Click(int x, int y)
    {
        if (!SetCursorPos(x, y)) return false;
        Mouse(MOUSEEVENTF_MOVE);
        Thread.Sleep(300);
        return Mouse(MOUSEEVENTF_LEFTDOWN) && Mouse(MOUSEEVENTF_LEFTUP);
    }

    public static bool Hover(int x, int y) => SetCursorPos(x, y) && Mouse(MOUSEEVENTF_MOVE);

    public static bool Drag(int x1, int y1, int x2, int y2)
    {
        const int steps = 20;
        if (!Hover(x1, y1)) return false;
        Thread.Sleep(300);
        if (!Mouse(MOUSEEVENTF_LEFTDOWN)) return false;
        for (int i = 1; i <= steps; i++)
        {
            Hover(x1 + (x2 - x1) * i / steps, y1 + (y2 - y1) * i / steps);
            Thread.Sleep(30);
        }
        Thread.Sleep(300);
        return Mouse(MOUSEEVENTF_LEFTUP);
    }

    private static bool Mouse(uint flags) =>
        SendInput(1, [new MOUSE_INPUT { Type = INPUT_MOUSE, Flags = flags }], Marshal.SizeOf<MOUSE_INPUT>()) == 1;
}
