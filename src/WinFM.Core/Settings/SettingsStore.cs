using System.Text.Json;

namespace WinFM.Core.Settings;

public sealed class AppSettings
{
    // Name of a WPF Key. Down only switches from the bottom row, other keys switch at once.
    public string LauncherKey { get; set; } = "Down";

    // e.g. "Ctrl+Alt+Space", "Win+Shift+K" or "Copilot"; combinations with Win use the keyboard hook.
    public string Hotkey { get; set; } = "Ctrl+Alt+Space";

    // Opens the only remaining hit while typing, without Enter.
    public bool OpenSingleHit { get; set; }

    public bool VirtualDesktops { get; set; } = true;
}

public sealed class SettingsStore(string path)
{
    // Relaxed escaping keeps "+" readable for people editing the file by hand; it is never embedded in HTML.
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string DefaultPath =>
        System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WinFM", "settings.json");

    public string Path { get; } = path;

    // A missing or unreadable file gives the defaults, so a broken edit never stops WinFM from starting.
    public AppSettings Load()
    {
        try
        {
            return File.Exists(Path) ? JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(Path)) ?? new() : new();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return new();
        }
    }

    public void Save(AppSettings settings)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
        File.WriteAllText(Path, JsonSerializer.Serialize(settings, Options));
    }
}
