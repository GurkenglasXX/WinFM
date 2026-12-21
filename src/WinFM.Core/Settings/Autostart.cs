using Microsoft.Win32;

namespace WinFM.Core.Settings;

// Per-user autostart via the Run key; needs no admin rights.
public sealed class Autostart(string keyPath = @"Software\Microsoft\Windows\CurrentVersion\Run")
{
    private const string ValueName = "WinFM";

    public string KeyPath { get; } = keyPath;

    public bool IsEnabled(string exePath)
    {
        using var key = Registry.CurrentUser.OpenSubKey(KeyPath);
        return key?.GetValue(ValueName) as string == Quote(exePath);
    }

    public void Enable(string exePath)
    {
        using var key = Registry.CurrentUser.CreateSubKey(KeyPath);
        key.SetValue(ValueName, Quote(exePath));
    }

    public void Disable()
    {
        using var key = Registry.CurrentUser.OpenSubKey(KeyPath, writable: true);
        key?.DeleteValue(ValueName, throwOnMissingValue: false);
    }

    private static string Quote(string path) => $"\"{path}\"";
}
