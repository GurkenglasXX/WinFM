using WinFM.Core.Settings;

namespace WinFM.Tests;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "WinFM.Tests." + Guid.NewGuid().ToString("N"));
    private string File => Path.Combine(_dir, "settings.json");

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void MissingFile_GivesDefaults()
    {
        var settings = new SettingsStore(File).Load();

        Assert.Equal("Down", settings.LauncherKey);
        Assert.Equal("Ctrl+Alt+Space", settings.Hotkey);
        Assert.False(settings.OpenSingleHit);
        Assert.True(settings.VirtualDesktops);
    }

    [Fact]
    public void SavedSettings_RoundTrip()
    {
        var store = new SettingsStore(File);

        store.Save(new AppSettings { LauncherKey = "Tab" });

        Assert.Equal("Tab", store.Load().LauncherKey);
    }

    [Fact]
    public void SavedFile_IsReadableByHand()
    {
        new SettingsStore(File).Save(new AppSettings { Hotkey = "Ctrl+Alt+K" });

        Assert.Contains("\"Ctrl+Alt+K\"", System.IO.File.ReadAllText(File));
    }

    [Fact]
    public void CorruptFile_GivesDefaults()
    {
        Directory.CreateDirectory(_dir);
        System.IO.File.WriteAllText(File, "{ kaputt");

        Assert.Equal("Down", new SettingsStore(File).Load().LauncherKey);
    }

    [Fact]
    public void MissingProperty_KeepsDefault()
    {
        Directory.CreateDirectory(_dir);
        System.IO.File.WriteAllText(File, "{}");

        Assert.Equal("Down", new SettingsStore(File).Load().LauncherKey);
    }
}
