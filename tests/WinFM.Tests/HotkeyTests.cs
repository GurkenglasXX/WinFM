using WinFM.Core.Hotkeys;

namespace WinFM.Tests;

public class HotkeyGestureTests
{
    [Fact]
    public void Parse_ModifiersAndKey()
    {
        Assert.True(HotkeyGesture.TryParse("Ctrl+Alt+Space", out var g));
        Assert.Equal(new HotkeyGesture(HotkeyModifiers.Ctrl | HotkeyModifiers.Alt, 0x20), g);
    }

    [Fact]
    public void Parse_IsCaseInsensitiveAndIgnoresSpaces()
    {
        Assert.True(HotkeyGesture.TryParse(" win + shift + f23 ", out var g));
        Assert.Equal(new HotkeyGesture(HotkeyModifiers.Win | HotkeyModifiers.Shift, 0x86), g);
    }

    [Fact]
    public void Parse_CopilotAlias()
    {
        Assert.True(HotkeyGesture.TryParse("Copilot", out var g));
        Assert.Equal(new HotkeyGesture(HotkeyModifiers.Win | HotkeyModifiers.Shift, 0x86), g);
    }

    [Theory]
    [InlineData("Ctrl+K", 0x4B)]
    [InlineData("Alt+7", 0x37)]
    [InlineData("Ctrl+F1", 0x70)]
    [InlineData("Win+Tab", 0x09)]
    public void Parse_KeyNames(string text, uint vk)
    {
        Assert.True(HotkeyGesture.TryParse(text, out var g));
        Assert.Equal(vk, g.Vk);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Ctrl+Alt")]
    [InlineData("Ctrl+Foo")]
    [InlineData("Ctrl+A+B")]
    public void Parse_RejectsInvalid(string text)
    {
        Assert.False(HotkeyGesture.TryParse(text, out _));
    }

    [Fact]
    public void Display_UsesGermanKeyNames()
    {
        Assert.Equal("Strg+Alt+Leertaste", new HotkeyGesture(HotkeyModifiers.Ctrl | HotkeyModifiers.Alt, 0x20).Display);
        Assert.Equal("Win+Umschalt+F23", new HotkeyGesture(HotkeyModifiers.Win | HotkeyModifiers.Shift, 0x86).Display);
    }

    [Fact]
    public void FromKey_TakesCombinationWithModifier()
    {
        Assert.Equal(new HotkeyGesture(HotkeyModifiers.Ctrl | HotkeyModifiers.Alt, 0x4B),
            HotkeyGesture.FromKey(0x4B, HotkeyModifiers.Ctrl | HotkeyModifiers.Alt));
    }

    [Fact]
    public void FromKey_TakesHighFunctionKeyAlone()
    {
        Assert.Equal(new HotkeyGesture(HotkeyModifiers.None, 0x86), HotkeyGesture.FromKey(0x86, HotkeyModifiers.None));
    }

    [Theory]
    [InlineData(0x0D)]
    [InlineData(0x09)]
    [InlineData(0x41)]
    public void FromKey_RejectsPlainKeys(uint vk)
    {
        Assert.Null(HotkeyGesture.FromKey(vk, HotkeyModifiers.None));
    }

    [Theory]
    [InlineData(0x11)]
    [InlineData(0xA2)]
    [InlineData(0x5B)]
    [InlineData(0x10)]
    public void FromKey_RejectsModifierKeyItself(uint vk)
    {
        Assert.Null(HotkeyGesture.FromKey(vk, HotkeyModifiers.Ctrl));
    }

    [Fact]
    public void FromKey_RejectsUnknownKey()
    {
        Assert.Null(HotkeyGesture.FromKey(0xBA, HotkeyModifiers.Ctrl));
    }

    [Fact]
    public void ToString_CanBeParsedBack()
    {
        var g = new HotkeyGesture(HotkeyModifiers.Win | HotkeyModifiers.Shift, 0x86);

        Assert.True(HotkeyGesture.TryParse(g.ToString(), out var back));
        Assert.Equal(g, back);
    }

    [Fact]
    public void NeedsHook_OnlyWithWinModifier()
    {
        Assert.False(new HotkeyGesture(HotkeyModifiers.Ctrl | HotkeyModifiers.Alt, 0x20).NeedsHook);
        Assert.True(new HotkeyGesture(HotkeyModifiers.Win | HotkeyModifiers.Shift, 0x86).NeedsHook);
    }
}

public class HotkeyMatcherTests
{
    private static readonly HotkeyGesture Copilot = new(HotkeyModifiers.Win | HotkeyModifiers.Shift, 0x86);
    private const HotkeyModifiers WinShift = HotkeyModifiers.Win | HotkeyModifiers.Shift;

    [Fact]
    public void KeyDownWithExactModifiers_Fires()
    {
        var m = new HotkeyMatcher(Copilot);

        Assert.Equal(KeyAction.Fire, m.OnKey(0x86, down: true, WinShift));
    }

    [Fact]
    public void ExtraModifier_PassesThrough()
    {
        var m = new HotkeyMatcher(Copilot);

        Assert.Equal(KeyAction.Pass, m.OnKey(0x86, down: true, WinShift | HotkeyModifiers.Ctrl));
    }

    [Fact]
    public void MissingModifier_PassesThrough()
    {
        var m = new HotkeyMatcher(Copilot);

        Assert.Equal(KeyAction.Pass, m.OnKey(0x86, down: true, HotkeyModifiers.Shift));
    }

    [Fact]
    public void KeyUpAfterFire_IsSwallowed()
    {
        var m = new HotkeyMatcher(Copilot);
        m.OnKey(0x86, down: true, WinShift);

        Assert.Equal(KeyAction.Swallow, m.OnKey(0x86, down: false, WinShift));
    }

    [Fact]
    public void AutoRepeat_IsSwallowedWithoutFiringAgain()
    {
        var m = new HotkeyMatcher(Copilot);
        m.OnKey(0x86, down: true, WinShift);

        Assert.Equal(KeyAction.Swallow, m.OnKey(0x86, down: true, WinShift));
    }

    [Fact]
    public void KeyUpWithoutFire_PassesThrough()
    {
        var m = new HotkeyMatcher(Copilot);

        Assert.Equal(KeyAction.Pass, m.OnKey(0x86, down: false, WinShift));
    }

    [Fact]
    public void OtherKeys_PassThrough()
    {
        var m = new HotkeyMatcher(Copilot);

        Assert.Equal(KeyAction.Pass, m.OnKey(0x41, down: true, WinShift));
    }

    [Fact]
    public void SecondPress_FiresAgain()
    {
        var m = new HotkeyMatcher(Copilot);
        m.OnKey(0x86, down: true, WinShift);
        m.OnKey(0x86, down: false, WinShift);

        Assert.Equal(KeyAction.Fire, m.OnKey(0x86, down: true, WinShift));
    }
}

public class HotkeyRecorderTests
{
    private const HotkeyModifiers WinShift = HotkeyModifiers.Win | HotkeyModifiers.Shift;

    [Fact]
    public void Combination_IsRecordedAndSwallowed()
    {
        var r = new HotkeyRecorder();

        Assert.Equal(KeyAction.Fire, r.OnKey(0x86, down: true, WinShift));
        Assert.Equal(new HotkeyGesture(WinShift, 0x86), r.Gesture);
        Assert.Equal(KeyAction.Swallow, r.OnKey(0x86, down: false, WinShift));
    }

    [Fact]
    public void RepeatAfterReleasingModifiers_KeepsCombination()
    {
        var r = new HotkeyRecorder();
        r.OnKey(0x86, down: true, WinShift);

        Assert.Equal(KeyAction.Swallow, r.OnKey(0x86, down: true, HotkeyModifiers.None));
        Assert.Equal(new HotkeyGesture(WinShift, 0x86), r.Gesture);
    }

    [Fact]
    public void SecondCombination_ReplacesFirst()
    {
        var r = new HotkeyRecorder();
        r.OnKey(0x86, down: true, WinShift);
        r.OnKey(0x86, down: false, WinShift);

        Assert.Equal(KeyAction.Fire, r.OnKey(0x4B, down: true, HotkeyModifiers.Ctrl));
        Assert.Equal(new HotkeyGesture(HotkeyModifiers.Ctrl, 0x4B), r.Gesture);
    }

    [Theory]
    [InlineData(0x09)]
    [InlineData(0x0D)]
    [InlineData(0x1B)]
    [InlineData(0xA2)]
    public void PlainKeysAndModifiers_PassThrough(uint vk)
    {
        var r = new HotkeyRecorder();

        Assert.Equal(KeyAction.Pass, r.OnKey(vk, down: true, HotkeyModifiers.None));
        Assert.Equal(KeyAction.Pass, r.OnKey(vk, down: false, HotkeyModifiers.None));
        Assert.Null(r.Gesture);
    }
}
