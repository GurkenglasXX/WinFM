namespace WinFM.Core.Hotkeys;

// Same bit values as the MOD_* flags of RegisterHotKey.
[Flags]
public enum HotkeyModifiers : uint { None = 0, Alt = 0x1, Ctrl = 0x2, Shift = 0x4, Win = 0x8 }

public sealed record HotkeyGesture(HotkeyModifiers Modifiers, uint Vk)
{
    private static readonly (string Name, HotkeyModifiers Flag, string Display)[] ModifierNames =
    [
        ("Win", HotkeyModifiers.Win, "Win"),
        ("Ctrl", HotkeyModifiers.Ctrl, "Strg"),
        ("Alt", HotkeyModifiers.Alt, "Alt"),
        ("Shift", HotkeyModifiers.Shift, "Umschalt"),
    ];

    private static readonly Dictionary<string, uint> KeyNames = BuildKeyNames();

    private static readonly Dictionary<uint, string> DisplayNames = new()
    {
        [0x20] = "Leertaste", [0x09] = "Tab", [0x0D] = "Eingabe", [0x1B] = "Esc",
        [0x25] = "←", [0x26] = "↑", [0x27] = "→", [0x28] = "↓",
    };

    public static HotkeyGesture Default { get; } = new(HotkeyModifiers.Ctrl | HotkeyModifiers.Alt, 0x20);

    // RegisterHotKey cannot take Win combinations the shell reserves (e.g. the Copilot key), so those go through the hook.
    public bool NeedsHook => Modifiers.HasFlag(HotkeyModifiers.Win);

    public string Display =>
        string.Join('+', ModifierNames.Where(m => Modifiers.HasFlag(m.Flag)).Select(m => m.Display)
            .Append(DisplayNames.TryGetValue(Vk, out var d) ? d : KeyNames.First(k => k.Value == Vk).Key));

    // For recording a hotkey from a key press. Plain keys are rejected so Tab, Enter and typing keep working;
    // F13–F24 are allowed alone because no keyboard types with them.
    public static HotkeyGesture? FromKey(uint vk, HotkeyModifiers modifiers)
    {
        if (!KeyNames.ContainsValue(vk)) return null;
        if (modifiers == HotkeyModifiers.None && vk is < 0x7C or > 0x87) return null;
        return new HotkeyGesture(modifiers, vk);
    }

    public static bool TryParse(string text, out HotkeyGesture gesture)
    {
        gesture = Default;
        if (string.Equals(text.Trim(), "Copilot", StringComparison.OrdinalIgnoreCase))
        {
            gesture = new HotkeyGesture(HotkeyModifiers.Win | HotkeyModifiers.Shift, 0x86);
            return true;
        }

        var modifiers = HotkeyModifiers.None;
        uint? vk = null;
        foreach (var part in text.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var modifier = ModifierNames.FirstOrDefault(m => string.Equals(m.Name, part, StringComparison.OrdinalIgnoreCase));
            if (modifier.Name is not null) modifiers |= modifier.Flag;
            else if (vk is null && KeyNames.TryGetValue(part, out var key)) vk = key;
            else return false;
        }
        if (vk is null) return false;
        gesture = new HotkeyGesture(modifiers, vk.Value);
        return true;
    }

    public override string ToString() =>
        string.Join('+', ModifierNames.Where(m => Modifiers.HasFlag(m.Flag)).Select(m => m.Name)
            .Append(KeyNames.First(k => k.Value == Vk).Key));

    private static Dictionary<string, uint> BuildKeyNames()
    {
        var names = new Dictionary<string, uint>(StringComparer.OrdinalIgnoreCase)
        {
            ["Space"] = 0x20, ["Tab"] = 0x09, ["Enter"] = 0x0D, ["Esc"] = 0x1B,
            ["Left"] = 0x25, ["Up"] = 0x26, ["Right"] = 0x27, ["Down"] = 0x28,
        };
        for (char c = 'A'; c <= 'Z'; c++) names[c.ToString()] = c;
        for (char c = '0'; c <= '9'; c++) names[c.ToString()] = c;
        for (uint i = 1; i <= 24; i++) names[$"F{i}"] = 0x6F + i;
        return names;
    }
}

public enum KeyAction { Pass, Swallow, Fire }

// Decides per key event of a low-level hook; the caller swallows the event unless the result is Pass.
public sealed class HotkeyMatcher(HotkeyGesture gesture)
{
    private bool _active;

    public HotkeyGesture Gesture { get; } = gesture;

    public KeyAction OnKey(uint vk, bool down, HotkeyModifiers held)
    {
        if (vk != Gesture.Vk) return KeyAction.Pass;
        if (!down)
        {
            if (!_active) return KeyAction.Pass;
            _active = false;
            return KeyAction.Swallow;
        }
        if (_active) return KeyAction.Swallow;
        if (held != Gesture.Modifiers) return KeyAction.Pass;
        _active = true;
        return KeyAction.Fire;
    }
}

// Records the last valid combination; plain keys (Tab, Enter, Esc) and lone modifiers keep their normal meaning.
public sealed class HotkeyRecorder
{
    private uint? _heldKey;

    public HotkeyGesture? Gesture { get; private set; }

    public KeyAction OnKey(uint vk, bool down, HotkeyModifiers held)
    {
        if (vk == _heldKey)
        {
            if (!down) _heldKey = null;
            return KeyAction.Swallow;
        }
        if (!down || HotkeyGesture.FromKey(vk, held) is not { } gesture) return KeyAction.Pass;
        _heldKey = vk;
        Gesture = gesture;
        return KeyAction.Fire;
    }
}
