using Microsoft.Win32;
using WinFM.Core.Settings;

namespace WinFM.Tests;

public sealed class AutostartTests : IDisposable
{
    private readonly string _keyPath = @"Software\WinFM.Tests." + Guid.NewGuid().ToString("N");
    private const string Exe = @"C:\Programme\WinFM\WinFM.App.exe";

    public void Dispose() => Registry.CurrentUser.DeleteSubKeyTree(_keyPath, throwOnMissingSubKey: false);

    [Fact]
    public void Enable_WritesQuotedPath()
    {
        new Autostart(_keyPath).Enable(Exe);

        using var key = Registry.CurrentUser.OpenSubKey(_keyPath);
        Assert.Equal($"\"{Exe}\"", key?.GetValue("WinFM"));
    }

    [Fact]
    public void IsEnabled_TrueAfterEnable()
    {
        var autostart = new Autostart(_keyPath);
        autostart.Enable(Exe);

        Assert.True(autostart.IsEnabled(Exe));
    }

    [Fact]
    public void IsEnabled_FalseForOtherPath()
    {
        var autostart = new Autostart(_keyPath);
        autostart.Enable(@"C:\alt\WinFM.App.exe");

        Assert.False(autostart.IsEnabled(Exe));
    }

    [Fact]
    public void Disable_RemovesEntry()
    {
        var autostart = new Autostart(_keyPath);
        autostart.Enable(Exe);

        autostart.Disable();

        Assert.False(autostart.IsEnabled(Exe));
    }

    [Fact]
    public void Disable_WithoutEntry_DoesNothing()
    {
        new Autostart(_keyPath).Disable();
    }
}
